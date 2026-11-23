using ICanHelp.Application.Abstractions;
using ICanHelp.Application.DTO;

namespace ICanHelp.Application.Queries;

/// <summary>Moja dostępność („jestem w okolicy”); brak albo już wygasła → null (404).</summary>
public sealed record GetMyPresence : IQuery<PresenceDto?>
{
    public Guid UserId { get; init; }
}

/// <summary>
/// Dopasowanie w drugą stronę: otwarte ogłoszenia z ostatnich 24 h w strefie mojej dostępności (kategoria,
/// podkategorie; bez własnych), od najbliższych. Bez powiadomień. Brak aktywnej dostępności → null (404).
/// </summary>
public sealed record GetPresenceNearby : IQuery<IReadOnlyList<AnnouncementDto>?>
{
    public Guid UserId { get; init; }
    public int Limit { get; init; } = 20;
}

/// <summary>
/// Dla zleceniodawcy: ilu pomocników ma teraz aktywną dostępność albo trasę, do której pasuje ogłoszenie.
/// Tylko liczba (nigdy pozycje ani nazwiska), tylko dla właściciela – inny / brak ogłoszenia → null (404).
/// </summary>
public sealed record GetHelpersNearby : IQuery<HelpersNearbyDto?>
{
    public Guid AnnouncementId { get; init; }
    public Guid UserId { get; init; }
}
