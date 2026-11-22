using ICanHelp.Core.Entities;
using ICanHelp.Core.Enums;
using ICanHelp.Core.Repositories;
using ICanHelp.Core.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace ICanHelp.Infrastructure.DAL.Repositories;

internal sealed class AnnouncementRepository(ICanHelpDbContext db) : IAnnouncementRepository
{
    // The whole aggregate is loaded (offers + images + edit history + job exits), so its rules can be checked in memory.
    public Task<Announcement?> GetByIdAsync(Id id, CancellationToken cancellationToken = default)
        => db.Announcements
            .Include(a => a.Offers)
            .Include(a => a.Images)
            .Include(a => a.Changes)
            .Include(a => a.JobExits)
            .AsSplitQuery()
            .SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Announcement>> GetUnfinishedInvolvingAsync(UserId userId,
        CancellationToken cancellationToken = default)
        => await db.Announcements
            .Include(a => a.Offers)
            .Include(a => a.Images)
            .Include(a => a.Changes)
            .Include(a => a.JobExits)
            .AsSplitQuery()
            .Where(a => a.Status == AnnouncementStatus.Open
                        || a.Status == AnnouncementStatus.Accepted
                        || a.Status == AnnouncementStatus.InProgress)
            .Where(a => a.OwnerId == userId
                        || a.Offers.Any(o => o.HelperId == userId
                                             && (o.Status == OfferStatus.Pending || o.Status == OfferStatus.Accepted)))
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Announcement announcement, CancellationToken cancellationToken = default)
        => await db.Announcements.AddAsync(announcement, cancellationToken);

    public void Remove(Announcement announcement) => db.Announcements.Remove(announcement);
}
