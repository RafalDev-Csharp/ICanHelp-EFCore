using ICanHelp.Application.Commands;
using ICanHelp.Application.Commands.Handlers;
using ICanHelp.Application.DTO;
using ICanHelp.Application.Exceptions;
using ICanHelp.Application.Tests.Fakes;
using ICanHelp.Core.Entities;
using ICanHelp.Core.Entities.Users;
using ICanHelp.Core.Enums;
using ICanHelp.Core.Exceptions;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Application.Tests.Commands;

/// <summary>
/// Krok 16: „jestem w okolicy” – jedna dostępność na użytkownika (poza limitem alertów), zgoda przy włączeniu,
/// odświeżanie pozycji, koniec; „aktywuj teraz” dla zapisanego alertu.
/// </summary>
public class PresenceHandlersTests
{
    private readonly InMemoryUserRepository _users = new();
    private readonly InMemoryCategoryRepository _categories = new();
    private readonly InMemoryAnnouncementAlertRepository _alerts = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FixedClock _clock = new();

    private readonly User _user;
    private readonly Category _plumbing;
    private readonly Category _painting;

    private static readonly LocationDto Augustow = new() { Latitude = 53.84, Longitude = 22.98 };
    private static readonly LocationDto Suwalki = new() { Latitude = 54.10, Longitude = 22.93 };

    public PresenceHandlersTests()
    {
        _user = new User(UserId.New(), "hydraulik", "Jan Hydraulik", FakePasswordManager.Prefix + "Haslo123!",
            new ContactData("hydraulik@example.com", "+48600100200", "Polska", "Augustów", "16-300"), _clock.UtcNow);
        _users.Users.Add(_user);

        _plumbing = new Category(Id.New(), "Hydraulika");
        _plumbing.AddSubcategory(Id.New(), "Cieknący kran");
        _painting = new Category(Id.New(), "Malowanie");
        _painting.AddSubcategory(Id.New(), "Ściany");
        _categories.Categories.AddRange([_plumbing, _painting]);
    }

    private StartPresence StartCommand() => new()
    {
        UserId = _user.Id,
        Position = Augustow,
        RadiusKm = 5,
        CategoryId = _plumbing.Id,
        Hours = 3,
        LocationConsent = true
    };

    private StartPresenceHandler StartHandler() => new(_alerts, _categories, _users, _unitOfWork, _clock);
    private MovePresenceHandler MoveHandler() => new(_alerts, _unitOfWork, _clock);

    [Fact]
    public async Task Start_AddsOnePresence_OutsideTheLimitOfAlerts()
    {
        for (var i = 0; i < 10; i++)
        {
            _alerts.Alerts.Add(new Core.Entities.Alerts.AnnouncementAlert(Id.New(), _user.Id, $"Alert {i}",
                AlertKind.Area, _plumbing.Id, [], [new Location(53.84, 22.98)], 5, _clock.UtcNow));
        }

        await StartHandler().HandleAsync(StartCommand());

        var presence = _alerts.Alerts.Single(a => a.Kind == AlertKind.Presence);
        presence.UserId.ShouldBe(_user.Id);
        presence.Center.ShouldBe(new Location(53.84, 22.98));
        presence.CategoryId!.Value.ShouldBe(_plumbing.Id.Value);
        presence.ExpiresAt.ShouldBe(_clock.UtcNow.AddHours(3));
        _unitOfWork.Executions.ShouldBe(1);
    }

    [Fact]
    public async Task StartAgain_OverwritesTheSamePresence()
    {
        await StartHandler().HandleAsync(StartCommand());
        _clock.UtcNow = _clock.UtcNow.AddMinutes(20);

        await StartHandler().HandleAsync(StartCommand() with
        {
            Position = Suwalki, RadiusKm = 10, CategoryId = null, Hours = 1
        });

        var presence = _alerts.Alerts.ShouldHaveSingleItem();
        presence.Center.ShouldBe(new Location(54.10, 22.93));
        presence.RadiusKm.ShouldBe(10);
        presence.CategoryId.ShouldBeNull();
        presence.ExpiresAt.ShouldBe(_clock.UtcNow.AddHours(1));
    }

    [Fact]
    public async Task Start_WithoutConsent_OrPosition_IsInvalid()
    {
        await Should.ThrowAsync<InvalidAlertException>(() =>
            StartHandler().HandleAsync(StartCommand() with { LocationConsent = false }));
        await Should.ThrowAsync<InvalidAlertException>(() =>
            StartHandler().HandleAsync(StartCommand() with { Position = null }));
        await Should.ThrowAsync<InvalidAlertException>(() =>
            StartHandler().HandleAsync(StartCommand() with { Hours = 12 }));
        await Should.ThrowAsync<InvalidAlertException>(() =>
            StartHandler().HandleAsync(StartCommand() with { Hours = double.NaN }));

        _alerts.Alerts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_WithASubcategoryOfAnotherCategory_IsInvalid()
        => await Should.ThrowAsync<InvalidCategoryException>(() =>
            StartHandler().HandleAsync(StartCommand() with
            {
                SubcategoryIds = [_painting.Subcategories.First().Id.Value]
            }));

    [Fact]
    public async Task Move_SavesOnlyRealMoves_AndWithoutPresenceIs404()
    {
        await Should.ThrowAsync<PresenceNotFoundException>(() =>
            MoveHandler().HandleAsync(new MovePresence { UserId = _user.Id, Position = Suwalki }));

        await StartHandler().HandleAsync(StartCommand());
        var presence = _alerts.Alerts.ShouldHaveSingleItem();

        // Za wcześnie – bez zapisu, bez błędu.
        _clock.UtcNow = _clock.UtcNow.AddSeconds(20);
        await MoveHandler().HandleAsync(new MovePresence { UserId = _user.Id, Position = Suwalki });
        presence.Center.ShouldBe(new Location(53.84, 22.98));

        _clock.UtcNow = _clock.UtcNow.AddMinutes(5);
        await MoveHandler().HandleAsync(new MovePresence { UserId = _user.Id, Position = Suwalki });
        presence.Center.ShouldBe(new Location(54.10, 22.93));

        // Po wygaśnięciu – 404 (włącz ponownie).
        _clock.UtcNow = _clock.UtcNow.AddHours(3);
        await Should.ThrowAsync<PresenceNotFoundException>(() =>
            MoveHandler().HandleAsync(new MovePresence { UserId = _user.Id, Position = Augustow }));
    }

    [Fact]
    public async Task Stop_RemovesThePresence_AndTwiceIsFine()
    {
        await StartHandler().HandleAsync(StartCommand());
        var handler = new StopPresenceHandler(_alerts, _unitOfWork);

        await handler.HandleAsync(new StopPresence(_user.Id));
        await handler.HandleAsync(new StopPresence(_user.Id));

        _alerts.Alerts.ShouldBeEmpty();
    }

    [Fact]
    public async Task ActivateNow_SetsActiveUntil_PresenceAndStrangersGet404()
    {
        var route = new Core.Entities.Alerts.AnnouncementAlert(Id.New(), _user.Id, "Z pracy", AlertKind.Route,
            _plumbing.Id, [], [new Location(54.10, 22.93), new Location(53.84, 22.98)], 5, _clock.UtcNow);
        _alerts.Alerts.Add(route);
        var handler = new ActivateAlertNowHandler(_alerts, _unitOfWork, _clock);

        await handler.HandleAsync(new ActivateAlertNow { AlertId = route.Id, UserId = _user.Id, Hours = 2 });
        route.ActiveUntil.ShouldBe(_clock.UtcNow.AddHours(2));

        await Should.ThrowAsync<AlertNotFoundException>(() =>
            handler.HandleAsync(new ActivateAlertNow { AlertId = route.Id, UserId = Guid.NewGuid(), Hours = 2 }));

        await StartHandler().HandleAsync(StartCommand());
        var presence = _alerts.Alerts.Single(a => a.Kind == AlertKind.Presence);
        await Should.ThrowAsync<AlertNotFoundException>(() =>
            handler.HandleAsync(new ActivateAlertNow { AlertId = presence.Id, UserId = _user.Id, Hours = 2 }));
    }
}
