using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Core.Exceptions;

/// <summary>
/// The account cannot be deleted while the user takes part in a job that is not finished (accepted or in progress) –
/// he has to abandon or interrupt it first, so the other side knows what happened (409).
/// </summary>
public sealed class ActiveJobBlocksAccountDeletionException : DomainRuleException
{
    public Guid AnnouncementId { get; }

    public ActiveJobBlocksAccountDeletionException(Id announcementId)
        : base($"The account cannot be deleted during an unfinished job (announcement {announcementId.Value}). " +
               "Abandon or interrupt the job first.")
    {
        AnnouncementId = announcementId.Value;
    }
}
