using ICanHelp.Application.Abstractions;
using ICanHelp.Application.Alerts;
using ICanHelp.Application.DTO;
using ICanHelp.Application.Queries;
using ICanHelp.Application.Time;
using ICanHelp.Core.Enums;
using ICanHelp.Core.Repositories;
using ICanHelp.Core.ValueObjects;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace ICanHelp.Infrastructure.DAL.Handlers;

internal sealed class GetMyPresenceHandler(ICanHelpDbContext db, IClock clock) : IQueryHandler<GetMyPresence, PresenceDto?>
{
    public async Task<PresenceDto?> HandleAsync(GetMyPresence query, CancellationToken cancellationToken = default)
    {
        var userId = new UserId(query.UserId);
        var now = clock.UtcNow;

        var presence = await db.AnnouncementAlerts
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.UserId == userId && a.Kind == AlertKind.Presence && a.ExpiresAt > now,
                cancellationToken);

        return presence is null
            ? null
            : new PresenceDto
            {
                Position = presence.Points[0].AsDto(),
                RadiusKm = presence.RadiusKm,
                CategoryId = presence.CategoryId?.Value,
                SubcategoryIds = presence.SubcategoryIds.Select(s => s.Value).ToList(),
                ExpiresAt = presence.ExpiresAt!.Value,
                PositionUpdatedAt = presence.UpdatedAt ?? presence.CreatedAt
            };
    }
}

/// <summary>
/// Otwarte ogłoszenia z ostatnich 24 h w strefie dostępności, od najbliższych – to samo dopasowanie co przy
/// powiadomieniu (strefa z triggera, kategoria, podkategorie), tylko w drugą stronę.
/// </summary>
internal sealed class GetPresenceNearbyHandler(ICanHelpDbContext db, IClock clock)
    : IQueryHandler<GetPresenceNearby, IReadOnlyList<AnnouncementDto>?>
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    // Podkategorie filtrujemy w pamięci (lista w JSON) – z bazy bierzemy najwyżej tyle najbliższych kandydatów.
    private const int MaxCandidates = 500;

    public async Task<IReadOnlyList<AnnouncementDto>?> HandleAsync(GetPresenceNearby query,
        CancellationToken cancellationToken = default)
    {
        var userId = new UserId(query.UserId);
        var now = clock.UtcNow;

        var presence = await db.AnnouncementAlerts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.Kind == AlertKind.Presence && a.ExpiresAt > now)
            .Select(a => new
            {
                a.CategoryId,
                a.SubcategoryIds,
                Shape = EF.Property<Geometry?>(a, Spatial.AlertShape),
                Zone = EF.Property<Geometry?>(a, Spatial.AlertZone)
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (presence is null)
        {
            return null;
        }

        if (presence.Zone is null || presence.Shape is null)
        {
            return [];
        }

        var zone = presence.Zone;
        var categoryId = presence.CategoryId;
        var since = now - MaxAge;
        var limit = Math.Clamp(query.Limit, 1, Paging.MaxPageSize);

        var open = db.Announcements
            .AsNoTracking()
            .Where(a => a.Status == AnnouncementStatus.Open
                        && a.OwnerId != userId
                        && a.CreatedAt >= since
                        // GeoPoint.STIntersects(@zone) – indeks IX_Announcements_GeoPoint.
                        && EF.Property<Point>(a, Spatial.GeoPoint).Intersects(zone));

        if (categoryId is not null)
        {
            open = open.Where(a => a.CategoryId == categoryId);
        }

        var candidates = await open
            .ToListRows(distanceFrom: presence.Shape)
            .OrderBy(r => r.DistanceMeters)
            .Take(MaxCandidates)
            .ToListAsync(cancellationToken);

        return candidates
            .Where(x => presence.SubcategoryIds.Count == 0
                        || presence.SubcategoryIds.Contains(x.Announcement.SubcategoryId))
            .Take(limit)
            .Select(x => x.AsDto())
            .ToList();
    }
}

/// <summary>
/// Liczba pomocników, którzy teraz „są w okolicy” albo mają aktywną trasę pasującą do ogłoszenia – to samo
/// dopasowanie co przy powiadomieniu (<see cref="IAnnouncementAlertRepository.FindCandidatesAsync"/> + domena).
/// </summary>
internal sealed class GetHelpersNearbyHandler(ICanHelpDbContext db, IAnnouncementAlertRepository alerts,
    AlertOptions options, IClock clock) : IQueryHandler<GetHelpersNearby, HelpersNearbyDto?>
{
    public async Task<HelpersNearbyDto?> HandleAsync(GetHelpersNearby query,
        CancellationToken cancellationToken = default)
    {
        var userId = new UserId(query.UserId);
        var announcementId = new Id(query.AnnouncementId);

        var announcement = await db.Announcements
            .AsNoTracking()
            .Where(a => a.Id == announcementId && a.OwnerId == userId)
            .Select(a => new { a.CategoryId, a.SubcategoryId, a.Location })
            .SingleOrDefaultAsync(cancellationToken);

        if (announcement is null)
        {
            return null;
        }

        var now = clock.UtcNow;
        var timeZone = options.GetTimeZone();

        var candidates = await alerts.FindCandidatesAsync(announcement.CategoryId, userId, announcement.Location, now,
            cancellationToken);

        var count = candidates
            .Select(c => c.Alert)
            .Where(a => a.Kind is AlertKind.Presence or AlertKind.Route
                        && a.Matches(announcement.CategoryId, announcement.SubcategoryId)
                        && a.IsActiveAt(now, timeZone))
            .Select(a => a.UserId)
            .Distinct()
            .Count();

        return new HelpersNearbyDto(count);
    }
}
