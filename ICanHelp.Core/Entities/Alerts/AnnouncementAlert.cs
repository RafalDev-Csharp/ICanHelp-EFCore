using ICanHelp.Core.Enums;
using ICanHelp.Core.Exceptions;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Core.Entities.Alerts;

/// <summary>
/// Aggregate root (Krok 14): "let me know about new announcements of this category near here / on my way".
/// <list type="bullet">
/// <item><see cref="AlertKind.Area"/> – <see cref="RadiusKm"/> around one point (<see cref="Center"/>, e.g. home),</item>
/// <item><see cref="AlertKind.Route"/> – <see cref="RadiusKm"/> on both sides of a line (<see cref="RoutePoints"/>, e.g.
/// work → home; the polyline comes from a routing service on the client).</item>
/// <item><see cref="AlertKind.Country"/> – everywhere (no points, <see cref="RadiusKm"/> = 0).</item>
/// <item><see cref="AlertKind.Presence"/> (Krok 16, "jestem w okolicy") – <see cref="RadiusKm"/> around the user's current
/// position until <see cref="ExpiresAt"/>; created by <see cref="StartPresence"/>, at most one per user, no history.</item>
/// </list>
/// A saved alert can also be turned on "now, for N hours" regardless of its schedule (<see cref="ActivateFor"/>).
/// No <see cref="CategoryId"/> = every category (then no subcategories either).
/// The domain keeps plain points; the geometry (<c>Shape</c> = point or LINESTRING, <c>Zone</c> = shape buffered by the
/// radius in metres) exists only in the database (Infrastructure), so Core stays free of NetTopologySuite.
/// Category, subcategories and the schedule are checked here (<see cref="Matches"/>, <see cref="IsActiveAt"/>).
/// </summary>
public class AnnouncementAlert
{
    public const int MaxPerUser = 10;
    public const double MinRadiusKm = 0.5;
    public const double MaxRadiusKm = 50;
    public const int MaxRoutePoints = 1000;
    public const int MaxSubcategories = 20;

    /// <summary>"Jestem w okolicy" / "aktywuj teraz": from half an hour to a working day.</summary>
    public static readonly TimeSpan MinActiveFor = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan MaxActiveFor = TimeSpan.FromHours(8);

    /// <summary>A new position of a presence is saved at most once a minute and only after moving more than 200 m.</summary>
    public static readonly TimeSpan MinPresenceMoveInterval = TimeSpan.FromMinutes(1);
    public const double MinPresenceMoveMeters = 200;

    public const string PresenceName = "Jestem w okolicy";

    public Id Id { get; private set; }

    /// <summary>The owner – the only person who sees and changes the alert and gets its notifications.</summary>
    public UserId UserId { get; private set; }

    public StringObject Name { get; private set; }
    public AlertKind Kind { get; private set; }

    /// <summary><c>null</c> = every category.</summary>
    public Id? CategoryId { get; private set; }

    /// <summary>Subcategories of <see cref="CategoryId"/>; empty = the whole category.</summary>
    public IReadOnlyList<Id> SubcategoryIds { get; private set; }

    /// <summary>Area: exactly one point (the centre). Route: the polyline, at least two points. Country: none.</summary>
    public IReadOnlyList<Location> Points { get; private set; }

    public double RadiusKm { get; private set; }

    /// <summary>Days when the alert works (<see cref="WeekDays.All"/> = every day).</summary>
    public WeekDays ActiveDays { get; private set; }

    /// <summary>Optional hours (local time) when the alert works; both or none. From &gt; To = over midnight.</summary>
    public TimeOnly? ActiveFrom { get; private set; }
    public TimeOnly? ActiveTo { get; private set; }

    public bool IsEnabled { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    /// <summary>Presence only: when the availability ends (afterwards the alert is ignored and removed in the background).</summary>
    public DateTime? ExpiresAt { get; private set; }

    /// <summary>Other kinds: "active now" until this moment, regardless of the days/hours of the schedule.</summary>
    public DateTime? ActiveUntil { get; private set; }

    public Location? Center => Kind is AlertKind.Area or AlertKind.Presence ? Points[0] : null;
    public IReadOnlyList<Location> RoutePoints => Kind == AlertKind.Route ? Points : Array.Empty<Location>();

    // Required by EF Core.
    private AnnouncementAlert()
    {
    }

    public AnnouncementAlert(Id id, UserId userId, StringObject name, AlertKind kind, Id? categoryId,
        IEnumerable<Id> subcategoryIds, IEnumerable<Location> points, double radiusKm, DateTime createdAtUtc)
    {
        if (!Enum.IsDefined(kind) || kind == AlertKind.Presence)
        {
            throw new InvalidAlertException($"Alert kind: {kind} is invalid.");
        }

        Id = id;
        UserId = userId;
        Kind = kind;
        Name = name;
        CategoryId = categoryId;
        SubcategoryIds = ToSubcategories(categoryId, subcategoryIds);
        Points = ToPoints(kind, points);
        RadiusKm = ToRadius(kind, radiusKm);
        ActiveDays = WeekDays.All;
        IsEnabled = true;
        CreatedAt = createdAtUtc;
    }

    /// <summary>
    /// Krok 16: "jestem tu przez N godzin" – the current position, a radius and categories until now + duration.
    /// The handler makes sure the user has at most one (an existing one is restarted with <see cref="RestartPresence"/>).
    /// </summary>
    public static AnnouncementAlert StartPresence(Id id, UserId userId, Location position, double radiusKm,
        Id? categoryId, IEnumerable<Id> subcategoryIds, TimeSpan duration, DateTime nowUtc)
    {
        var alert = new AnnouncementAlert
        {
            Id = id,
            UserId = userId,
            Name = PresenceName,
            Kind = AlertKind.Presence,
            Points = [],
            SubcategoryIds = [],
            ActiveDays = WeekDays.All,
            IsEnabled = true,
            CreatedAt = nowUtc
        };

        alert.SetPresence(position, radiusKm, categoryId, subcategoryIds, duration, nowUtc);
        return alert;
    }

    /// <summary>Turning the availability on again overwrites everything: position, radius, categories and time.</summary>
    public void RestartPresence(UserId actorId, Location position, double radiusKm, Id? categoryId,
        IEnumerable<Id> subcategoryIds, TimeSpan duration, DateTime nowUtc)
    {
        EnsureOwner(actorId);
        EnsurePresence();

        SetPresence(position, radiusKm, categoryId, subcategoryIds, duration, nowUtc);
        IsEnabled = true;
        UpdatedAt = nowUtc;
    }

    /// <summary>
    /// A new position while the app is open. Saved only when the last save was at least
    /// <see cref="MinPresenceMoveInterval"/> ago and the user moved more than <see cref="MinPresenceMoveMeters"/>;
    /// otherwise nothing changes and the result is <c>false</c> (the database does not recompute the zone for nothing).
    /// </summary>
    public bool MovePresence(UserId actorId, Location position, DateTime nowUtc)
    {
        EnsureOwner(actorId);
        EnsurePresence();

        if (IsExpiredAt(nowUtc))
        {
            throw new DomainRuleException("Your availability has already ended – turn it on again.");
        }

        var lastSavedAt = UpdatedAt ?? CreatedAt;
        if (nowUtc - lastSavedAt < MinPresenceMoveInterval
            || Points[0].DistanceMetersTo(position) <= MinPresenceMoveMeters)
        {
            return false;
        }

        Points = [position];
        UpdatedAt = nowUtc;
        return true;
    }

    /// <summary>
    /// "Wracam teraz trasą do domu (2 h)": the alert works from now for <paramref name="duration"/> regardless of the
    /// days/hours of its schedule (quiet hours still apply to live delivery). Turns a disabled alert on.
    /// </summary>
    public void ActivateFor(UserId actorId, TimeSpan duration, DateTime nowUtc)
    {
        EnsureOwner(actorId);
        EnsureNotPresence();

        ActiveUntil = nowUtc + ToDuration(duration);
        IsEnabled = true;
        UpdatedAt = nowUtc;
    }

    /// <summary>Presence after <see cref="ExpiresAt"/>; other kinds never expire.</summary>
    public bool IsExpiredAt(DateTime atUtc) => Kind == AlertKind.Presence && ExpiresAt <= atUtc;

    /// <summary>A user can have at most <see cref="MaxPerUser"/> alerts (the handler counts them).</summary>
    public static void EnsureCanCreate(int alertsOwned)
    {
        if (alertsOwned >= MaxPerUser)
        {
            throw new DomainRuleException($"You can have at most {MaxPerUser} alerts.");
        }
    }

    /// <summary>
    /// New values (the handler fills the ones not sent in PATCH with the current ones). The kind cannot change –
    /// a route stays a route. The database recomputes the zone when the points or the radius change.
    /// </summary>
    public void Update(UserId actorId, StringObject name, Id? categoryId, IEnumerable<Id> subcategoryIds,
        IEnumerable<Location> points, double radiusKm, DateTime changedAtUtc)
    {
        EnsureOwner(actorId);
        EnsureNotPresence();

        var newPoints = ToPoints(Kind, points);
        var newSubcategories = ToSubcategories(categoryId, subcategoryIds);
        var newRadius = ToRadius(Kind, radiusKm);

        Name = name;
        CategoryId = categoryId;
        SubcategoryIds = newSubcategories;

        // A new list only when the points really differ – EF then does not rewrite the shape for nothing.
        if (!Points.SequenceEqual(newPoints))
        {
            Points = newPoints;
        }

        RadiusKm = newRadius;
        UpdatedAt = changedAtUtc;
    }

    /// <summary>When the alert works: days and optional hours (local time). No hours = all day.</summary>
    public void SetSchedule(UserId actorId, WeekDays activeDays, TimeOnly? activeFrom, TimeOnly? activeTo,
        DateTime changedAtUtc)
    {
        EnsureOwner(actorId);
        EnsureNotPresence();

        if (activeDays == WeekDays.None || (activeDays & ~WeekDays.All) != 0)
        {
            throw new InvalidAlertException("Choose at least one day of the week.");
        }

        if (activeFrom.HasValue != activeTo.HasValue)
        {
            throw new InvalidAlertException("Give both hours (from and to) or none.");
        }

        if (activeFrom.HasValue && activeFrom == activeTo)
        {
            throw new InvalidAlertException("Hours from and to must differ (no hours = all day).");
        }

        ActiveDays = activeDays;
        ActiveFrom = activeFrom;
        ActiveTo = activeTo;
        UpdatedAt = changedAtUtc;
    }

    public void Enable(UserId actorId, DateTime changedAtUtc) => SetEnabled(actorId, true, changedAtUtc);

    public void Disable(UserId actorId, DateTime changedAtUtc) => SetEnabled(actorId, false, changedAtUtc);

    public bool IsOwnedBy(UserId userId) => UserId == userId;

    /// <summary>Is the alert interested in an announcement of this category/subcategory (geometry is checked by the DB)?</summary>
    public bool Matches(Id categoryId, Id subcategoryId)
        => IsEnabled
           && (CategoryId is null || CategoryId == categoryId)
           && (SubcategoryIds.Count == 0 || SubcategoryIds.Contains(subcategoryId));

    /// <summary>
    /// Does the alert work at <paramref name="atUtc"/>? Presence – until <see cref="ExpiresAt"/>; others – while
    /// "active now" (<see cref="ActiveUntil"/>), otherwise by the schedule in <paramref name="timeZone"/>.
    /// Enabled / category are checked by <see cref="Matches"/>.
    /// </summary>
    public bool IsActiveAt(DateTime atUtc, TimeZoneInfo timeZone)
    {
        if (Kind == AlertKind.Presence)
        {
            return !IsExpiredAt(atUtc);
        }

        if (ActiveUntil > atUtc)
        {
            return true;
        }

        var utc = DateTime.SpecifyKind(atUtc, DateTimeKind.Utc);
        return IsScheduledAt(TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone));
    }

    /// <summary>
    /// Does the schedule allow a notification at <paramref name="localTime"/> (the user's time zone – the caller converts)?
    /// For hours over midnight (22:00–06:00) the day is the day of <paramref name="localTime"/>.
    /// </summary>
    public bool IsScheduledAt(DateTime localTime)
    {
        if (!ActiveDays.Includes(localTime.DayOfWeek))
        {
            return false;
        }

        if (ActiveFrom is not { } from || ActiveTo is not { } to)
        {
            return true;
        }

        var time = TimeOnly.FromDateTime(localTime);
        return from < to
            ? time >= from && time < to
            : time >= from || time < to;
    }

    // ---------- rules ----------

    private void SetEnabled(UserId actorId, bool enabled, DateTime changedAtUtc)
    {
        EnsureOwner(actorId);

        if (IsEnabled == enabled)
        {
            return;
        }

        IsEnabled = enabled;
        UpdatedAt = changedAtUtc;
    }

    private void EnsureOwner(UserId actorId)
    {
        if (actorId != UserId)
        {
            throw new DomainRuleException("Only the owner can change the alert.");
        }
    }

    private void EnsurePresence()
    {
        if (Kind != AlertKind.Presence)
        {
            throw new DomainRuleException("This alert is not the availability (jestem w okolicy).");
        }
    }

    private void EnsureNotPresence()
    {
        if (Kind == AlertKind.Presence)
        {
            throw new DomainRuleException("The availability (jestem w okolicy) is changed by turning it on again.");
        }
    }

    private void SetPresence(Location position, double radiusKm, Id? categoryId, IEnumerable<Id> subcategoryIds,
        TimeSpan duration, DateTime nowUtc)
    {
        var newPoints = ToPoints(AlertKind.Presence, [position ?? throw new InvalidAlertException("Position is required.")]);
        var newSubcategories = ToSubcategories(categoryId, subcategoryIds);
        var newRadius = ToRadius(AlertKind.Presence, radiusKm);
        var expiresAt = nowUtc + ToDuration(duration);

        if (!Points.SequenceEqual(newPoints))
        {
            Points = newPoints;
        }

        CategoryId = categoryId;
        SubcategoryIds = newSubcategories;
        RadiusKm = newRadius;
        ExpiresAt = expiresAt;
    }

    private static TimeSpan ToDuration(TimeSpan duration)
    {
        if (duration < MinActiveFor || duration > MaxActiveFor)
        {
            throw new InvalidAlertException(
                $"Time must be between {MinActiveFor.TotalHours:0.#} and {MaxActiveFor.TotalHours:0.#} hours.");
        }

        return duration;
    }

    /// <summary>Country has no zone – whatever was sent, the radius is 0.</summary>
    private static double ToRadius(AlertKind kind, double radiusKm)
    {
        if (kind == AlertKind.Country)
        {
            return 0;
        }

        if (double.IsNaN(radiusKm) || radiusKm is < MinRadiusKm or > MaxRadiusKm)
        {
            throw new InvalidAlertException($"Radius must be between {MinRadiusKm} and {MaxRadiusKm} km.");
        }

        return radiusKm;
    }

    private static Location[] ToPoints(AlertKind kind, IEnumerable<Location> points)
    {
        var list = (points ?? throw new InvalidAlertException("Points are required.")).ToArray();

        if (kind == AlertKind.Country)
        {
            if (list.Length != 0)
            {
                throw new InvalidAlertException("A country alert has no points.");
            }

            return list;
        }

        if (kind is AlertKind.Area or AlertKind.Presence)
        {
            if (list.Length != 1)
            {
                throw new InvalidAlertException("An area alert needs exactly one point (the centre).");
            }

            return list;
        }

        if (list.Length is < 2 or > MaxRoutePoints)
        {
            throw new InvalidAlertException($"A route needs 2–{MaxRoutePoints} points.");
        }

        // The database (geography LINESTRING) does not accept two identical points one after another.
        for (var i = 1; i < list.Length; i++)
        {
            if (list[i] == list[i - 1])
            {
                throw new InvalidAlertException("Two consecutive points of the route are the same.");
            }
        }

        return list;
    }

    private static Id[] ToSubcategories(Id? categoryId, IEnumerable<Id>? subcategoryIds)
    {
        var list = (subcategoryIds ?? []).Distinct().ToArray();

        if (categoryId is null && list.Length > 0)
        {
            throw new InvalidAlertException("Subcategories need a category (no category = every category).");
        }

        if (list.Length > MaxSubcategories)
        {
            throw new InvalidAlertException($"An alert can have at most {MaxSubcategories} subcategories.");
        }

        return list;
    }
}
