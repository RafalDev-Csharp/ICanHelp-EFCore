using ICanHelp.Core.Entities.Alerts;
using ICanHelp.Core.Enums;
using ICanHelp.Core.Repositories;
using ICanHelp.Core.ValueObjects;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
// NetTopologySuite.Geometries ma własny typ Location – tu chodzi o punkt z domeny.
using Location = ICanHelp.Core.ValueObjects.Location;

namespace ICanHelp.Infrastructure.DAL.Repositories;

internal sealed class AnnouncementAlertRepository(ICanHelpDbContext db) : IAnnouncementAlertRepository
{
    public Task<AnnouncementAlert?> GetByIdAsync(Id id, CancellationToken cancellationToken = default)
        => db.AnnouncementAlerts.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<int> CountByUserAsync(UserId userId, CancellationToken cancellationToken = default)
        => db.AnnouncementAlerts.CountAsync(a => a.UserId == userId && a.Kind != AlertKind.Presence,
            cancellationToken);

    public Task<AnnouncementAlert?> GetPresenceAsync(UserId userId, CancellationToken cancellationToken = default)
        => db.AnnouncementAlerts.SingleOrDefaultAsync(a => a.UserId == userId && a.Kind == AlertKind.Presence,
            cancellationToken);

    public async Task<IReadOnlyList<AlertCandidate>> FindCandidatesAsync(Id categoryId, UserId excludedUserId,
        Location point, DateTime atUtc, CancellationToken cancellationToken = default)
    {
        var origin = Spatial.CreatePoint(point.Latitude, point.Longitude);

        // Zone.STIntersects(@point) = 1 – can use the spatial index IX_AnnouncementAlerts_Zone (the radius is already
        // in the zone, so it does not differ per row in the condition). Distance from the shape: centre or route line.
        // Country (no zone) – every point; no category – every category. Expired availability – skipped already here.
        var rows = await db.AnnouncementAlerts
            .Where(a => a.IsEnabled
                        && (a.CategoryId == null || a.CategoryId == categoryId)
                        && a.UserId != excludedUserId
                        && (a.ExpiresAt == null || a.ExpiresAt > atUtc)
                        && (a.Kind == AlertKind.Country
                            || EF.Property<Geometry>(a, Spatial.AlertZone).Intersects(origin)))
            .Select(a => new
            {
                Alert = a,
                Distance = a.Kind == AlertKind.Country
                    ? 0
                    : EF.Property<Geometry>(a, Spatial.AlertShape).Distance(origin)
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new AlertCandidate(r.Alert, r.Distance)).ToList();
    }

    public async Task AddAsync(AnnouncementAlert alert, CancellationToken cancellationToken = default)
        => await db.AnnouncementAlerts.AddAsync(alert, cancellationToken);

    public void Remove(AnnouncementAlert alert) => db.AnnouncementAlerts.Remove(alert);
}
