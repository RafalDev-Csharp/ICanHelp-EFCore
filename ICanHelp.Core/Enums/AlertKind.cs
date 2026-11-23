namespace ICanHelp.Core.Enums;

/// <summary>What an announcement alert watches (Krok 14).</summary>
public enum AlertKind
{
    /// <summary>A circle around one point (e.g. home): <c>RadiusKm</c> around <c>Center</c>.</summary>
    Area,

    /// <summary>A corridor along a route (e.g. work → home): <c>RadiusKm</c> on both sides of the line.</summary>
    Route,

    /// <summary>The whole country (the app works only in Poland): no points, no radius – every new announcement.</summary>
    Country,

    /// <summary>
    /// Krok 16, "jestem w okolicy": the user's current position for a few hours (<c>ExpiresAt</c>), turned on by hand.
    /// At most one per user, outside the limit of alerts, not on the list of alerts (<c>api/me/presence</c>).
    /// </summary>
    Presence
}
