using ICanHelp.Api.Tests.Infrastructure;
using ICanHelp.Application.DTO;

namespace ICanHelp.Api.Tests;

/// <summary>RODO: zgoda przy rejestracji i usunięcie konta (anonimizacja, sprzątanie, blokada przy trwającym zleceniu).</summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AccountDeletionTests
{
    private readonly ApiFactory _factory;

    public AccountDeletionTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SignUp_WithoutConsent_Returns400()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];

        var response = await _factory.CreateClient().PostAsJsonAsync("/api/users/sign-up", new
        {
            userName = $"user{suffix}",
            fullName = "Test User",
            email = $"user{suffix}@example.com",
            password = TestApi.Password,
            phoneNumber = "+48600100200",
            country = "Polska",
            city = "Kraków",
            postalCode = "30-001"
        });

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "TermsNotAccepted");
    }

    [Fact]
    public async Task Delete_WithoutToken_Returns401()
    {
        var response = await _factory.CreateClient().DeleteAccountAsync(TestApi.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Delete_WithWrongPassword_Returns400_AndAccountStays()
    {
        var user = await _factory.CreateUserAsync();

        var response = await user.Client.DeleteAccountAsync("ZleHaslo123!");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "WrongPassword");
        (await _factory.CreateClient().SignInAsync(user.Email, user.Password)).ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Delete_DuringAcceptedJob_Returns409()
    {
        var owner = await _factory.CreateUserAsync();
        var helper = await _factory.CreateUserAsync();
        var announcementId = await owner.CreateAnnouncementAsync();
        var offerId = await helper.MakeOfferAsync(announcementId, 120m);
        (await owner.Client.PostEmptyAsync($"/api/announcements/{announcementId}/offers/{offerId}/accept"))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await (await helper.Client.DeleteAccountAsync(helper.Password))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "ActiveJobBlocksAccountDeletion");
        await (await owner.Client.DeleteAccountAsync(owner.Password))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "ActiveJobBlocksAccountDeletion");
    }

    [Fact]
    public async Task Delete_RemovesPersonalData_CancelsOwnAnnouncements_WithdrawsOffers()
    {
        var user = await _factory.CreateUserAsync();
        var other = await _factory.CreateUserAsync();
        var ownId = await user.CreateAnnouncementAsync(title: "Moje ogłoszenie do anulowania");
        var foreignId = await other.CreateAnnouncementAsync();
        var offerId = await user.MakeOfferAsync(foreignId, 130m);
        (await user.Client.PutAsync($"/api/announcements/{foreignId}/like", content: null)).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        // Osobna sesja – po usunięciu jej refresh token ma przestać działać.
        var signIn = await _factory.CreateClient().PostAsJsonAsync("/api/users/sign-in",
            new { email = user.Email, password = user.Password });
        var session = await signIn.ReadAsync<JwtDto>();

        (await user.Client.DeleteAccountAsync(user.Password)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Zalogować się nie da, sesji nie da się odświeżyć, a stary token niczego już nie utworzy.
        await (await _factory.CreateClient().PostAsJsonAsync("/api/users/sign-in",
                new { email = user.Email, password = user.Password }))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");
        await (await _factory.CreateClient().PostAsJsonAsync("/api/users/refresh",
                new { refreshToken = session.RefreshToken }))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "InvalidRefreshToken");
        (await user.Client.PostAsJsonAsync($"/api/announcements/{foreignId}/conversations", new { }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Publicznie konta już nie ma.
        var anonymous = _factory.CreateClient();
        (await anonymous.GetAsync($"/api/users/{user.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await anonymous.GetAsync($"/api/users/{user.Id}/profile")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await anonymous.GetAsync($"/api/users/{user.Id}/reliability")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Własne otwarte ogłoszenie anulowane, oferta u kogoś – wycofana (właściciel widzi „Konto usunięte”).
        var own = await anonymous.GetFromJsonAsync<AnnouncementDetailsDto>($"/api/announcements/{ownId}");
        own!.Status.ShouldBe("Cancelled");
        var foreign = await other.Client.GetFromJsonAsync<AnnouncementDetailsDto>($"/api/announcements/{foreignId}");
        foreign!.Status.ShouldBe("Open");
        foreign.Offers.Single(o => o.Id == offerId).Status.ShouldBe("Withdrawn");

        var json = await (await other.Client.GetAsync($"/api/announcements/{foreignId}")).Content.ReadAsStringAsync();
        json.ShouldNotContain(user.UserName);
        json.ShouldNotContain(user.Email);

        // Dane tylko tej osoby (tu: polubienia) skasowane – sprawdzamy jeszcze ważnym tokenem dostępu.
        var liked = await user.Client.GetFromJsonAsync<List<LikedAnnouncementDto>>(
            $"/api/users/{user.Id}/liked-announcements");
        liked!.ShouldBeEmpty();
    }

    [Fact]
    public async Task Delete_AfterCompletedJob_OtherSideSeesDeletedContact()
    {
        var owner = await _factory.CreateUserAsync();
        var helper = await _factory.CreateUserAsync();
        var announcementId = await owner.CreateAnnouncementAsync();
        var url = $"/api/announcements/{announcementId}";
        var offerId = await helper.MakeOfferAsync(announcementId, 120m);
        (await owner.Client.PostEmptyAsync($"{url}/offers/{offerId}/accept")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await owner.Client.PostEmptyAsync($"{url}/complete")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await helper.Client.DeleteAccountAsync(helper.Password)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var contact = await owner.Client.GetFromJsonAsync<AnnouncementContactDto>($"{url}/contact");
        contact!.IsDeleted.ShouldBeTrue();
        contact.FullName.ShouldBe("Konto usunięte");
        contact.ContactData.Email.ShouldBeEmpty();
        contact.ContactData.PhoneNumber.ShouldBeEmpty();

        // Zakończone zlecenie zostaje w historii właściciela.
        (await owner.Client.GetFromJsonAsync<AnnouncementDetailsDto>(url))!.Status.ShouldBe("Completed");
    }
}
