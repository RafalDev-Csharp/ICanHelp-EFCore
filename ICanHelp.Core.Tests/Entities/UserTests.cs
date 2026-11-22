using ICanHelp.Core.Entities.Users;
using ICanHelp.Core.Exceptions;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Core.Tests.Entities;

/// <summary>Zgoda przy rejestracji i usunięcie konta (RODO) – anonimizacja zamiast kasowania wiersza.</summary>
public class UserTests
{
    private static readonly DateTime Now = new(2026, 11, 22, 12, 0, 0, DateTimeKind.Utc);

    private static User CreateUser(string userName = "jan.kowalski", string email = "jan@example.com")
    {
        var user = new User(UserId.New(), userName, "Jan Kowalski", "hashed:Haslo123!",
            new ContactData(email, "+48600100200", "Polska", "Kraków", "30-001"), Now.AddDays(-30));
        user.UpdateProfile(user.FullName, new Description("Złota rączka"), user.ContactData);
        return user;
    }

    [Fact]
    public void NewUser_HasNoConsentAndIsNotDeleted()
    {
        var user = CreateUser();

        user.TermsAcceptedAt.ShouldBeNull();
        user.DeletedAt.ShouldBeNull();
        user.IsDeleted.ShouldBeFalse();
    }

    [Fact]
    public void AcceptTerms_KeepsTheTimeAsProof()
    {
        var user = CreateUser();

        user.AcceptTerms(Now);

        user.TermsAcceptedAt.ShouldBe(Now);
    }

    [Fact]
    public void Delete_ReplacesAllPersonalDataAndLocksTheAccount()
    {
        var user = CreateUser();
        var id = user.Id;
        var createdAt = user.CreatedAt;

        user.Delete(Now);

        user.IsDeleted.ShouldBeTrue();
        user.DeletedAt.ShouldBe(Now);
        user.IsLocked.ShouldBeTrue();
        user.Id.ShouldBe(id);
        user.CreatedAt.ShouldBe(createdAt);

        user.FullName.Value.ShouldBe(User.DeletedFullName);
        user.UserName.Value.ShouldStartWith("usuniete-");
        user.UserName.Value.Length.ShouldBeLessThanOrEqualTo(30);
        user.Description.ShouldBeNull();
        user.ContactData.Email.Value.ShouldEndWith("@usuniete.invalid");
        user.ContactData.Email.Value.ShouldNotContain("jan");
        user.ContactData.PhoneNumber.Value.ShouldNotBe("+48600100200");
        user.ContactData.City.Value.ShouldBe("-");
        user.ContactData.PostalCode.Value.ShouldBe("-");
        user.PasswordHash.ShouldNotBe("hashed:Haslo123!");
    }

    [Fact]
    public void Delete_TwoAccounts_GetDifferentPlaceholders()
    {
        // Nazwa użytkownika i e-mail mają unikalne indeksy – zastępstwa nie mogą się powtórzyć.
        var first = CreateUser("anna", "anna@example.com");
        var second = CreateUser("marek", "marek@example.com");

        first.Delete(Now);
        second.Delete(Now);

        first.UserName.ShouldNotBe(second.UserName);
        first.ContactData.Email.ShouldNotBe(second.ContactData.Email);
    }

    [Fact]
    public void Delete_Twice_Throws()
    {
        var user = CreateUser();
        user.Delete(Now);

        Should.Throw<DomainRuleException>(() => user.Delete(Now.AddMinutes(1)));
        user.DeletedAt.ShouldBe(Now);
    }
}
