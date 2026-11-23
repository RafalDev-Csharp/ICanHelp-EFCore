using ICanHelp.Core.Entities.Alerts;
using ICanHelp.Core.Enums;
using ICanHelp.Core.Exceptions;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Core.Tests.Entities;

/// <summary>Krok 16: „jestem w okolicy” (Presence z wygaśnięciem) i „aktywuj teraz” dla zapisanego alertu.</summary>
public class AnnouncementAlertPresenceTests
{
    // 10.01.2026 to sobota.
    private static readonly DateTime Now = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    private static readonly Location Augustow = new(53.84, 22.98);
    private static readonly Location Suwalki = new(54.10, 22.93);

    private static readonly UserId Owner = UserId.New();
    private static readonly Id Plumbing = Id.New();
    private static readonly Id LeakingTap = Id.New();

    private static AnnouncementAlert Presence(double hours = 2, double radiusKm = 5)
        => AnnouncementAlert.StartPresence(Id.New(), Owner, Augustow, radiusKm, Plumbing, [], TimeSpan.FromHours(hours),
            Now);

    private static AnnouncementAlert Route()
        => new(Id.New(), Owner, "Suwałki → Augustów", AlertKind.Route, Plumbing, [], [Suwalki, Augustow], 5, Now);

    [Fact]
    public void StartPresence_IsAPointAroundThePosition_UntilExpiry()
    {
        var presence = Presence(hours: 3);

        presence.Kind.ShouldBe(AlertKind.Presence);
        presence.Name.Value.ShouldBe(AnnouncementAlert.PresenceName);
        presence.Center.ShouldBe(Augustow);
        presence.RadiusKm.ShouldBe(5);
        presence.ExpiresAt.ShouldBe(Now.AddHours(3));
        presence.IsEnabled.ShouldBeTrue();
        presence.Matches(Plumbing, LeakingTap).ShouldBeTrue();
    }

    [Theory]
    [InlineData(0.4)]
    [InlineData(8.1)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Presence_TimeOutOfRange_Throws(double hours)
        => Should.Throw<InvalidAlertException>(() => Presence(hours));

    [Theory]
    [InlineData(0.5)]
    [InlineData(8)]
    public void Presence_TimeOnTheLimits_IsAccepted(double hours)
        => Presence(hours).ExpiresAt.ShouldBe(Now.AddHours(hours));

    [Fact]
    public void Presence_RadiusIsValidatedLikeAnArea()
        => Should.Throw<InvalidAlertException>(() => Presence(radiusKm: 51));

    [Fact]
    public void Presence_IsActiveUntilExpiry_ThenNot()
    {
        var presence = Presence(hours: 2);

        presence.IsActiveAt(Now.AddMinutes(119), Utc).ShouldBeTrue();
        presence.IsExpiredAt(Now.AddMinutes(119)).ShouldBeFalse();

        presence.IsActiveAt(Now.AddHours(2), Utc).ShouldBeFalse();
        presence.IsExpiredAt(Now.AddHours(2)).ShouldBeTrue();
    }

    [Fact]
    public void Presence_IgnoresTheSchedule_ItHasNone()
    {
        // Sobota w nocy – bez znaczenia, liczy się tylko czas wygaśnięcia.
        var presence = AnnouncementAlert.StartPresence(Id.New(), Owner, Augustow, 5, null, [], TimeSpan.FromHours(8),
            new DateTime(2026, 1, 10, 23, 0, 0, DateTimeKind.Utc));

        presence.IsActiveAt(new DateTime(2026, 1, 11, 3, 0, 0, DateTimeKind.Utc), Utc).ShouldBeTrue();
        presence.ActiveDays.ShouldBe(WeekDays.All);
    }

    [Fact]
    public void RestartPresence_OverwritesPositionRadiusCategoriesAndTime()
    {
        var presence = Presence(hours: 1);
        var later = Now.AddMinutes(30);

        presence.RestartPresence(Owner, Suwalki, 10, null, [], TimeSpan.FromHours(4), later);

        presence.Center.ShouldBe(Suwalki);
        presence.RadiusKm.ShouldBe(10);
        presence.CategoryId.ShouldBeNull();
        presence.ExpiresAt.ShouldBe(later.AddHours(4));
        presence.UpdatedAt.ShouldBe(later);
    }

    [Fact]
    public void RestartPresence_ByAStranger_Throws()
        => Should.Throw<DomainRuleException>(() =>
            Presence().RestartPresence(UserId.New(), Suwalki, 5, null, [], TimeSpan.FromHours(1), Now));

    [Fact]
    public void MovePresence_SavedOnlyAfterAMinute_AndMoreThan200Metres()
    {
        var presence = Presence();
        var moved300M = new Location(Augustow.Latitude + 0.0027, Augustow.Longitude); // ~300 m na północ
        var moved100M = new Location(Augustow.Latitude + 0.0009, Augustow.Longitude); // ~100 m

        // Za wcześnie (mniej niż minuta od włączenia) – nawet daleko.
        presence.MovePresence(Owner, moved300M, Now.AddSeconds(30)).ShouldBeFalse();
        presence.Center.ShouldBe(Augustow);

        // Po minucie, ale za blisko.
        presence.MovePresence(Owner, moved100M, Now.AddMinutes(2)).ShouldBeFalse();
        presence.Center.ShouldBe(Augustow);

        // Po minucie i dalej niż 200 m – zapisane.
        presence.MovePresence(Owner, moved300M, Now.AddMinutes(2)).ShouldBeTrue();
        presence.Center.ShouldBe(moved300M);
        presence.UpdatedAt.ShouldBe(Now.AddMinutes(2));

        // Minuta liczy się od ostatniego zapisu.
        presence.MovePresence(Owner, Suwalki, Now.AddMinutes(2.5)).ShouldBeFalse();
        presence.MovePresence(Owner, Suwalki, Now.AddMinutes(3)).ShouldBeTrue();
    }

    [Fact]
    public void MovePresence_AfterExpiry_Throws()
        => Should.Throw<DomainRuleException>(() =>
            Presence(hours: 1).MovePresence(Owner, Suwalki, Now.AddHours(1)));

    [Fact]
    public void Presence_CannotBeChangedLikeASavedAlert()
    {
        var presence = Presence();

        Should.Throw<DomainRuleException>(() =>
            presence.Update(Owner, "Dom", Plumbing, [], [Suwalki], 5, Now));
        Should.Throw<DomainRuleException>(() =>
            presence.SetSchedule(Owner, WeekDays.Weekend, null, null, Now));
        Should.Throw<DomainRuleException>(() => presence.ActivateFor(Owner, TimeSpan.FromHours(1), Now));
    }

    [Fact]
    public void Presence_CannotBeCreatedAsASavedAlert()
        => Should.Throw<InvalidAlertException>(() =>
            new AnnouncementAlert(Id.New(), Owner, "Tu", AlertKind.Presence, Plumbing, [], [Augustow], 5, Now));

    [Fact]
    public void SavedAlert_NeverExpires()
    {
        var route = Route();

        route.ExpiresAt.ShouldBeNull();
        route.IsExpiredAt(Now.AddYears(1)).ShouldBeFalse();
        Should.Throw<DomainRuleException>(() => route.MovePresence(Owner, Augustow, Now));
    }

    [Fact]
    public void ActivateFor_WorksOutsideTheSchedule_UntilActiveUntil()
    {
        var route = Route();
        route.SetSchedule(Owner, WeekDays.Workdays, new TimeOnly(15, 0), new TimeOnly(18, 0), Now);

        // Sobota 12:00 – poza harmonogramem.
        route.IsActiveAt(Now, Utc).ShouldBeFalse();

        route.ActivateFor(Owner, TimeSpan.FromHours(2), Now);

        route.ActiveUntil.ShouldBe(Now.AddHours(2));
        route.IsActiveAt(Now.AddMinutes(90), Utc).ShouldBeTrue();
        route.IsActiveAt(Now.AddHours(2), Utc).ShouldBeFalse();

        // Harmonogram nadal działa po swojemu (poniedziałek 16:00).
        route.IsActiveAt(new DateTime(2026, 1, 12, 16, 0, 0, DateTimeKind.Utc), Utc).ShouldBeTrue();
    }

    [Fact]
    public void ActivateFor_TurnsADisabledAlertOn()
    {
        var route = Route();
        route.Disable(Owner, Now);

        route.ActivateFor(Owner, TimeSpan.FromMinutes(30), Now.AddMinutes(1));

        route.IsEnabled.ShouldBeTrue();
        route.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void ActivateFor_TimeOutOfRange_OrStranger_Throws()
    {
        var route = Route();

        Should.Throw<InvalidAlertException>(() => route.ActivateFor(Owner, TimeSpan.FromHours(9), Now));
        Should.Throw<InvalidAlertException>(() => route.ActivateFor(Owner, TimeSpan.FromMinutes(10), Now));
        Should.Throw<DomainRuleException>(() => route.ActivateFor(UserId.New(), TimeSpan.FromHours(1), Now));
    }

    [Fact]
    public void Schedule_UsesTheGivenTimeZone()
    {
        var route = Route();
        route.SetSchedule(Owner, WeekDays.All, new TimeOnly(15, 0), new TimeOnly(18, 0), Now);
        var warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

        // 14:30 UTC = 15:30 w Warszawie (zima, UTC+1).
        route.IsActiveAt(new DateTime(2026, 1, 12, 14, 30, 0, DateTimeKind.Utc), warsaw).ShouldBeTrue();
        route.IsActiveAt(new DateTime(2026, 1, 12, 14, 30, 0, DateTimeKind.Utc), Utc).ShouldBeFalse();
    }

    [Fact]
    public void Location_DistanceAugustowSuwalki_IsAbout29Km()
        => Augustow.DistanceMetersTo(Suwalki).ShouldBeInRange(28_500, 29_500);
}
