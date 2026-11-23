namespace ICanHelp.Application.DTO;

/// <summary>
/// Krok 16: my availability ("jestem w okolicy"). The position is shown only to its owner.
/// <see cref="PositionUpdatedAt"/> – when the position was last saved (start or a move of more than 200 m).
/// </summary>
public sealed record PresenceDto
{
    public LocationDto Position { get; init; } = new();
    public double RadiusKm { get; init; }

    /// <summary><c>null</c> = wszystkie kategorie.</summary>
    public Guid? CategoryId { get; init; }

    /// <summary>Empty = the whole category.</summary>
    public IReadOnlyList<Guid> SubcategoryIds { get; init; } = [];

    public DateTime ExpiresAt { get; init; }
    public DateTime PositionUpdatedAt { get; init; }
}

/// <summary>How many helpers are available near the announcement right now (only a number – privacy).</summary>
public sealed record HelpersNearbyDto(int Count);
