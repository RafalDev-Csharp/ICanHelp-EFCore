using System.Text.Json;
using System.Text.Json.Serialization;
using ICanHelp.Api.Tests.Infrastructure;
using ICanHelp.Application.DTO;
using ICanHelp.Application.Notifications;
using ICanHelp.Core.Enums;

namespace ICanHelp.Api.Tests;

/// <summary>
/// Krok 16, „jestem w okolicy”, na prawdziwym SQL Serverze: strefa z triggera, lista ogłoszeń przy włączeniu,
/// powiadomienia tylko do wygaśnięcia / usunięcia, odświeżanie pozycji, „aktywuj teraz” dla trasy, licznik pomocników.
/// Baza jest wspólna – każdy test ma swoich użytkowników i sprawdza swoje ogłoszenia; licznik pomocników – w Gdańsku,
/// z dala od ogłoszeń innych testów.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PresenceTests
{
    private const double AugustowLat = 53.84, AugustowLon = 22.98;
    private const double SuwalkiLat = 54.10, SuwalkiLon = 22.93;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiFactory _factory;

    public PresenceTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Start_ListsOpenAnnouncementsNearby_NearestFirst_AndGetShowsThePresence()
    {
        var plumber = await _factory.CreateUserAsync();
        var owner = await _factory.CreateUserAsync();
        var stranger = await _factory.CreateUserAsync();
        var category = await CategoryAsync(owner.Client);

        // Ełk – inne testy stawiają ogłoszenia koło Augustowa i Suwałk (lista ma limit).
        const double lat = 53.83, lon = 22.36;
        var twoKm = await CreateAnnouncementAsync(owner, category, lat + 0.018, lon, "2 km od pozycji");
        var halfKm = await CreateAnnouncementAsync(owner, category, lat + 0.0045, lon, "0,5 km od pozycji");
        var far = await CreateAnnouncementAsync(owner, category, lat + 0.11, lon, "12 km od pozycji");
        var own = await CreateAnnouncementAsync(plumber, category, lat, lon, "Moje własne");

        var response = await plumber.Client.PostAsJsonAsync("/api/me/presence?limit=100",
            PresenceBody(category.Id, lat, lon, radiusKm: 5, hours: 2));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var nearby = (await response.ReadAsync<List<AnnouncementDto>>())
            .Where(a => a.Id == twoKm || a.Id == halfKm || a.Id == far || a.Id == own)
            .ToList();

        nearby.Select(a => a.Id).ShouldBe(new[] { halfKm, twoKm });
        nearby[0].DistanceKm.ShouldNotBeNull().ShouldBeInRange(0.3, 0.7);

        var presence = await plumber.Client.GetFromJsonAsync<PresenceDto>("/api/me/presence", Json);
        presence.ShouldNotBeNull();
        presence.Position.Latitude.ShouldBe(lat);
        presence.RadiusKm.ShouldBe(5);
        presence.CategoryId.ShouldBe(category.Id);
        presence.ExpiresAt.ShouldBeInRange(DateTime.UtcNow.AddMinutes(115), DateTime.UtcNow.AddMinutes(121));

        // To samo później (np. po powrocie do aplikacji).
        (await plumber.Client.GetFromJsonAsync<List<AnnouncementDto>>("/api/me/presence/nearby"))!
            .ShouldContain(a => a.Id == halfKm);

        // Dostępność nie jest na liście alertów ani w ich limicie; obcy nie widzi cudzej pozycji.
        (await plumber.Client.GetFromJsonAsync<List<AlertDto>>("/api/me/alerts", Json))!.ShouldBeEmpty();
        (await stranger.Client.GetAsync("/api/me/presence")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.Client.GetAsync("/api/me/presence/nearby")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await plumber.Client.DeleteAsync("/api/me/presence")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await plumber.Client.GetAsync("/api/me/presence")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task NewAnnouncementInRadius_Notifies_NotAfterExpiry_NorAfterDelete()
    {
        var plumber = await _factory.CreateUserAsync();
        var owner = await _factory.CreateUserAsync();
        var category = await CategoryAsync(owner.Client);

        await StartAsync(plumber, category.Id, SuwalkiLat, SuwalkiLon, radiusKm: 3, hours: 2);

        var near = await CreateAnnouncementAsync(owner, category, 54.11, SuwalkiLon, "Blisko pomocnika");
        var outside = await CreateAnnouncementAsync(owner, category, 54.20, SuwalkiLon, "11 km – poza promieniem");
        await _factory.ProcessOutboxAsync();

        var notification = (await AlertNotificationsAsync(plumber, near)).ShouldHaveSingleItem();
        notification.Parameters[NotificationPayload.AlertKind].ShouldBe("Presence");
        notification.Title.ShouldBe("Nowe ogłoszenie blisko Ciebie");
        (await AlertNotificationsAsync(plumber, outside)).ShouldBeEmpty();

        // Wygasła (cofnięta o 3 h przy 2 h trwania) – nowe ogłoszenie już nic nie daje, GET → 404.
        await _factory.BackdatePresenceAsync(plumber.Id, TimeSpan.FromHours(3));
        var afterExpiry = await CreateAnnouncementAsync(owner, category, 54.11, SuwalkiLon, "Po wygaśnięciu");
        await _factory.ProcessOutboxAsync();
        (await AlertNotificationsAsync(plumber, afterExpiry)).ShouldBeEmpty();
        (await plumber.Client.GetAsync("/api/me/presence")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Włączona ponownie (nadpisuje wygasłą), a potem wyłączona – też nic.
        await StartAsync(plumber, category.Id, SuwalkiLat, SuwalkiLon, radiusKm: 3, hours: 1);
        (await plumber.Client.DeleteAsync("/api/me/presence")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var afterDelete = await CreateAnnouncementAsync(owner, category, 54.11, SuwalkiLon, "Po wyłączeniu");
        await _factory.ProcessOutboxAsync();
        (await AlertNotificationsAsync(plumber, afterDelete)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Put_SavesThePositionOnlyAfterAMinute_AndWithoutPresenceIs404()
    {
        var plumber = await _factory.CreateUserAsync();
        var category = await CategoryAsync(plumber.Client);
        var suwalki = new { latitude = SuwalkiLat, longitude = SuwalkiLon };

        await (await plumber.Client.PutAsJsonAsync("/api/me/presence", new { position = suwalki }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "PresenceNotFound");

        await StartAsync(plumber, category.Id, AugustowLat, AugustowLon, radiusKm: 5, hours: 2);

        // Zaraz po włączeniu – 204, ale bez zapisu.
        (await plumber.Client.PutAsJsonAsync("/api/me/presence", new { position = suwalki }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await plumber.Client.GetFromJsonAsync<PresenceDto>("/api/me/presence"))!.Position.Latitude
            .ShouldBe(AugustowLat);

        // Dwie minuty później – zapisane.
        await _factory.BackdatePresenceAsync(plumber.Id, TimeSpan.FromMinutes(2));
        (await plumber.Client.PutAsJsonAsync("/api/me/presence", new { position = suwalki }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var moved = await plumber.Client.GetFromJsonAsync<PresenceDto>("/api/me/presence");
        moved!.Position.Latitude.ShouldBe(SuwalkiLat);

        (await plumber.Client.DeleteAsync("/api/me/presence")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Start_InvalidData_400()
    {
        var plumber = await _factory.CreateUserAsync();
        var category = await CategoryAsync(plumber.Client);

        await (await plumber.Client.PostAsJsonAsync("/api/me/presence",
                PresenceBody(category.Id, AugustowLat, AugustowLon, 5, 2, consent: false)))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "InvalidAlert");
        await (await plumber.Client.PostAsJsonAsync("/api/me/presence",
                PresenceBody(category.Id, AugustowLat, AugustowLon, 5, hours: 9)))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "InvalidAlert");
        await (await plumber.Client.PostAsJsonAsync("/api/me/presence",
                PresenceBody(category.Id, AugustowLat, AugustowLon, radiusKm: 60, 2)))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "InvalidAlert");

        (await plumber.Client.GetAsync("/api/me/presence")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RouteActivatedNow_NotifiesOutsideItsSchedule()
    {
        var plumber = await _factory.CreateUserAsync();
        var owner = await _factory.CreateUserAsync();
        var category = await CategoryAsync(owner.Client);

        // Harmonogram: każdy dzień oprócz dzisiejszego (czas aplikacji = Warszawa).
        var warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");
        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, warsaw).DayOfWeek;
        var otherDays = (WeekDays.All & ~WeekDaysExtensions.From(today)).ToString();

        var created = await plumber.Client.PostAsJsonAsync("/api/me/alerts", new
        {
            name = "Z pracy",
            kind = "Route",
            categoryId = category.Id,
            routePoints = new[]
            {
                new { latitude = SuwalkiLat, longitude = SuwalkiLon },
                new { latitude = AugustowLat, longitude = AugustowLon }
            },
            radiusKm = 3,
            schedule = new { days = otherDays }
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var alertId = (await created.ReadAsync<CreatedDto>()).Id;

        var beforeActivation = await CreateAnnouncementAsync(owner, category, 53.97, 22.955, "Przed aktywacją");
        await _factory.ProcessOutboxAsync();
        (await AlertNotificationsAsync(plumber, beforeActivation)).ShouldBeEmpty();

        await (await plumber.Client.PostAsJsonAsync($"/api/me/alerts/{alertId}/activate-now", new { hours = 12 }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "InvalidAlert");
        (await plumber.Client.PostAsJsonAsync($"/api/me/alerts/{alertId}/activate-now", new { hours = 2 }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var alert = await plumber.Client.GetFromJsonAsync<AlertDto>($"/api/me/alerts/{alertId}", Json);
        alert!.ActiveUntil.ShouldNotBeNull().ShouldBeInRange(DateTime.UtcNow.AddMinutes(115), DateTime.UtcNow.AddMinutes(121));

        var afterActivation = await CreateAnnouncementAsync(owner, category, 53.97, 22.955, "Po aktywacji");
        await _factory.ProcessOutboxAsync();
        (await AlertNotificationsAsync(plumber, afterActivation)).ShouldHaveSingleItem()
            .Parameters[NotificationPayload.AlertKind].ShouldBe("Route");

        // Cudzy alert → 404.
        var stranger = await _factory.CreateUserAsync();
        await (await stranger.Client.PostAsJsonAsync($"/api/me/alerts/{alertId}/activate-now", new { hours = 2 }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "AlertNotFound");

        (await plumber.Client.DeleteAsync($"/api/me/alerts/{alertId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task HelpersNearby_CountsAvailableHelpers_OnlyForTheOwner()
    {
        // Gdańsk – z dala od ogłoszeń i dostępności innych testów.
        const double lat = 54.352, lon = 18.646;
        var owner = await _factory.CreateUserAsync();
        var first = await _factory.CreateUserAsync();
        var second = await _factory.CreateUserAsync();
        var stranger = await _factory.CreateUserAsync();
        var category = await CategoryAsync(owner.Client);

        var announcementId = await CreateAnnouncementAsync(owner, category, lat, lon, "Kran w Gdańsku");
        var url = $"/api/announcements/{announcementId}/helpers-nearby";

        (await owner.Client.GetFromJsonAsync<HelpersNearbyDto>(url))!.Count.ShouldBe(0);

        // Dwóch pomocników w okolicy + właściciel (jego się nie liczy).
        await StartAsync(first, category.Id, lat + 0.01, lon, radiusKm: 3, hours: 1);
        await StartAsync(second, categoryId: null, lat, lon + 0.01, radiusKm: 3, hours: 1);
        await StartAsync(owner, category.Id, lat, lon, radiusKm: 3, hours: 1);

        (await owner.Client.GetFromJsonAsync<HelpersNearbyDto>(url))!.Count.ShouldBe(2);

        // Wygasła dostępność się nie liczy.
        await _factory.BackdatePresenceAsync(second.Id, TimeSpan.FromHours(2));
        (await owner.Client.GetFromJsonAsync<HelpersNearbyDto>(url))!.Count.ShouldBe(1);

        // Tylko właściciel ogłoszenia; bez tokenu 401.
        (await stranger.Client.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await first.Client.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _factory.CreateClient().GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        foreach (var user in new[] { first, second, owner })
        {
            (await user.Client.DeleteAsync("/api/me/presence")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }
    }

    [Fact]
    public async Task WithoutToken_401()
        => (await _factory.CreateClient().GetAsync("/api/me/presence")).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);

    // ---------- helpers ----------

    private static async Task<CategoryDto> CategoryAsync(HttpClient client)
    {
        var categories = await client.GetFromJsonAsync<List<CategoryDto>>("/api/categories");
        return categories.ShouldNotBeNull().First(c => c.Subcategories.Count > 0);
    }

    private static object PresenceBody(Guid? categoryId, double latitude, double longitude, double radiusKm,
        double hours, bool consent = true) => new
    {
        position = new { latitude, longitude },
        radiusKm,
        categoryId,
        hours,
        locationConsent = consent
    };

    private static async Task StartAsync(TestUser user, Guid? categoryId, double latitude, double longitude,
        double radiusKm, double hours)
    {
        var response = await user.Client.PostAsJsonAsync("/api/me/presence",
            PresenceBody(categoryId, latitude, longitude, radiusKm, hours));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<Guid> CreateAnnouncementAsync(TestUser owner, CategoryDto category, double latitude,
        double longitude, string title)
    {
        var response = await owner.Client.PostAsJsonAsync("/api/announcements", new
        {
            categoryId = category.Id,
            subcategoryId = category.Subcategories[0].Id,
            difficulty = "Easy",
            title,
            description = "Ogłoszenie z testów dostępności.",
            budget = new { amount = 100m, currency = "PLN" },
            location = new { latitude, longitude }
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.ReadAsync<CreatedDto>()).Id;
    }

    private static async Task<List<NotificationDto>> AlertNotificationsAsync(TestUser user, Guid announcementId)
        => (await user.GetNotificationsAsync())
            .Where(n => n.Type == "NewAnnouncementNearby" && n.AnnouncementId == announcementId)
            .ToList();
}
