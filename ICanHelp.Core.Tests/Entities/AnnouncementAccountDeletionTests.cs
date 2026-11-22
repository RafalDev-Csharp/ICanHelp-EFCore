using ICanHelp.Core.Enums;
using ICanHelp.Core.Events;
using ICanHelp.Core.Exceptions;
using static ICanHelp.Core.Tests.Entities.AnnouncementTestData;

namespace ICanHelp.Core.Tests.Entities;

/// <summary>Usunięcie konta: co dzieje się z ogłoszeniami, w których użytkownik jeszcze uczestniczy.</summary>
public class AnnouncementAccountDeletionTests
{
    [Fact]
    public void Owner_OpenAnnouncement_IsCancelled()
    {
        var announcement = CreateAnnouncement();
        announcement.AddHelperOffer(Helper);

        announcement.LeaveBeforeAccountDeletion(OwnerId, Now);

        announcement.Status.ShouldBe(AnnouncementStatus.Cancelled);
    }

    [Fact]
    public void Helper_PendingOffer_IsWithdrawn_OthersStay()
    {
        var announcement = CreateAnnouncement();
        var own = announcement.AddHelperOffer(Helper);
        var other = announcement.AddHelperOffer(OtherHelper);
        announcement.ClearDomainEvents();

        announcement.LeaveBeforeAccountDeletion(Helper, Now.AddHours(1));

        announcement.Status.ShouldBe(AnnouncementStatus.Open);
        own.Status.ShouldBe(OfferStatus.Withdrawn);
        other.Status.ShouldBe(OfferStatus.Pending);
        var e = announcement.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<OfferWithdrawn>();
        e.OfferId.ShouldBe(own.Id.Value);
    }

    [Fact]
    public void Helper_WaitingForHisAnswerToCounterOffer_RejectsIt()
    {
        var announcement = CreateAnnouncement();
        var offer = announcement.AddHelperOffer(Helper);
        var counter = announcement.Counter(offer, OwnerId);
        announcement.ClearDomainEvents();

        announcement.LeaveBeforeAccountDeletion(Helper, Now.AddHours(2));

        counter.Status.ShouldBe(OfferStatus.Rejected);
        announcement.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<OfferRejected>();
    }

    [Theory]
    [InlineData(AnnouncementStatus.Accepted, true)]
    [InlineData(AnnouncementStatus.Accepted, false)]
    [InlineData(AnnouncementStatus.InProgress, true)]
    [InlineData(AnnouncementStatus.InProgress, false)]
    public void Participant_OfUnfinishedJob_CannotDeleteAccount(AnnouncementStatus status, bool owner)
    {
        var announcement = InStatus(status);

        var exception = Should.Throw<ActiveJobBlocksAccountDeletionException>(
            () => announcement.LeaveBeforeAccountDeletion(owner ? OwnerId : Helper, Now));

        exception.AnnouncementId.ShouldBe(announcement.Id.Value);
        announcement.Status.ShouldBe(status);
    }

    [Theory]
    [InlineData(AnnouncementStatus.Accepted)]
    [InlineData(AnnouncementStatus.Completed)]
    [InlineData(AnnouncementStatus.Interrupted)]
    [InlineData(AnnouncementStatus.Cancelled)]
    public void NotInvolvedOrFinished_NothingChanges(AnnouncementStatus status)
    {
        var announcement = InStatus(status);
        announcement.ClearDomainEvents();

        // Obcy w trwającym zleceniu i strona zakończonego – historia zostaje bez zmian.
        announcement.LeaveBeforeAccountDeletion(Stranger, Now);
        if (status != AnnouncementStatus.Accepted)
        {
            announcement.LeaveBeforeAccountDeletion(OwnerId, Now);
            announcement.LeaveBeforeAccountDeletion(Helper, Now);
        }

        announcement.Status.ShouldBe(status);
        announcement.DomainEvents.ShouldBeEmpty();
    }
}
