using ICanHelp.Application.Commands;
using ICanHelp.Application.Commands.Handlers;
using ICanHelp.Application.Exceptions;
using ICanHelp.Application.Tests.Fakes;
using ICanHelp.Core.Entities;
using ICanHelp.Core.Entities.Users;
using ICanHelp.Core.Enums;
using ICanHelp.Core.Exceptions;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Application.Tests.Commands;

public class DeleteAccountHandlerTests
{
    private const string Password = "Haslo123!";

    private readonly InMemoryUserRepository _users = new();
    private readonly InMemoryAnnouncementRepository _announcements = new();
    private readonly RecordingPersonalDataEraser _eraser = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FixedClock _clock = new();
    private readonly DeleteAccountHandler _handler;

    private readonly User _user;
    private readonly User _other;

    public DeleteAccountHandlerTests()
    {
        _handler = new DeleteAccountHandler(_users, _announcements, _eraser, new FakePasswordManager(), _unitOfWork,
            _clock);
        _user = AddUser("anna", "anna@example.com");
        _other = AddUser("marek", "marek@example.com");
    }

    [Fact]
    public async Task Delete_WithPassword_AnonymizesAccountAndErasesPersonalData()
    {
        await _handler.HandleAsync(new DeleteAccount { UserId = _user.Id, Password = Password });

        _user.IsDeleted.ShouldBeTrue();
        _user.DeletedAt.ShouldBe(_clock.UtcNow);
        _user.FullName.Value.ShouldBe(User.DeletedFullName);
        _eraser.Erased.ShouldHaveSingleItem().ShouldBe(_user.Id);
        _other.IsDeleted.ShouldBeFalse();
        _unitOfWork.Executions.ShouldBe(1);
    }

    [Fact]
    public async Task Delete_CancelsOwnOpenAnnouncements_AndWithdrawsPendingOffers()
    {
        var own = AddAnnouncement(_user);
        var foreign = AddAnnouncement(_other);
        var offer = foreign.AddOffer(Id.New(), _user.Id, Terms(), _clock.UtcNow);

        await _handler.HandleAsync(new DeleteAccount { UserId = _user.Id, Password = Password });

        own.Status.ShouldBe(AnnouncementStatus.Cancelled);
        foreign.Status.ShouldBe(AnnouncementStatus.Open);
        offer.Status.ShouldBe(OfferStatus.Withdrawn);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ZleHaslo1!")]
    public async Task Delete_WithWrongPassword_Throws_AndChangesNothing(string password)
    {
        var own = AddAnnouncement(_user);

        await Should.ThrowAsync<WrongPasswordException>(
            () => _handler.HandleAsync(new DeleteAccount { UserId = _user.Id, Password = password }));

        _user.IsDeleted.ShouldBeFalse();
        own.Status.ShouldBe(AnnouncementStatus.Open);
        _eraser.Erased.ShouldBeEmpty();
    }

    [Fact]
    public async Task Delete_DuringAcceptedJob_Throws_AndErasesNothing()
    {
        var foreign = AddAnnouncement(_other);
        var offer = foreign.AddOffer(Id.New(), _user.Id, Terms(), _clock.UtcNow);
        foreign.AcceptOffer(offer.Id, _other.Id, _clock.UtcNow);

        await Should.ThrowAsync<ActiveJobBlocksAccountDeletionException>(
            () => _handler.HandleAsync(new DeleteAccount { UserId = _user.Id, Password = Password }));

        _user.IsDeleted.ShouldBeFalse();
        _eraser.Erased.ShouldBeEmpty();
    }

    [Fact]
    public async Task Delete_AlreadyDeletedOrUnknown_Throws404()
    {
        _user.Delete(_clock.UtcNow);

        await Should.ThrowAsync<UserNotFoundException>(
            () => _handler.HandleAsync(new DeleteAccount { UserId = _user.Id, Password = Password }));
        await Should.ThrowAsync<UserNotFoundException>(
            () => _handler.HandleAsync(new DeleteAccount { UserId = Guid.NewGuid(), Password = Password }));
    }

    private User AddUser(string userName, string email)
    {
        var user = new User(UserId.New(), userName, "Test User", FakePasswordManager.Prefix + Password,
            new ContactData(email, "+48600100200", "Polska", "Kraków", "30-001"), _clock.UtcNow.AddDays(-30));
        _users.Users.Add(user);
        return user;
    }

    private Announcement AddAnnouncement(User owner)
    {
        var announcement = new Announcement(Id.New(), owner.Id, Id.New(), Id.New(), DifficultyLevel.Easy,
            "Cieknący kran", "Kran w kuchni cieknie od tygodnia.", Price.Pln(150), new Location(50.06, 19.94),
            _clock.UtcNow.AddDays(-1));
        _announcements.Announcements.Add(announcement);
        return announcement;
    }

    private OfferTerms Terms()
        => new(Price.Pln(120), _clock.UtcNow.AddDays(1), _clock.UtcNow.AddDays(1).AddHours(2));
}
