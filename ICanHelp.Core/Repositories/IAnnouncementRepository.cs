using ICanHelp.Core.Entities;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Core.Repositories;

public interface IAnnouncementRepository
{
    /// <summary>Loads the announcement together with its offers and images.</summary>
    Task<Announcement?> GetByIdAsync(Id id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whole aggregates that still involve the user: not finished (Open / Accepted / InProgress) and his own or with
    /// his pending or accepted offer. Account deletion goes through them (<see cref="Announcement.LeaveBeforeAccountDeletion"/>).
    /// </summary>
    Task<IReadOnlyList<Announcement>> GetUnfinishedInvolvingAsync(UserId userId,
        CancellationToken cancellationToken = default);

    Task AddAsync(Announcement announcement, CancellationToken cancellationToken = default);

    void Remove(Announcement announcement);
}
