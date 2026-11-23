using System.Text.Json.Serialization;
using ICanHelp.Application.Abstractions;
using ICanHelp.Application.DTO;

namespace ICanHelp.Application.Commands;

/// <summary>
/// Krok 16, „jestem w okolicy”: od teraz przez <see cref="Hours"/> (0,5–8) powiadomienia o nowych ogłoszeniach
/// w promieniu od bieżącej pozycji. Ponowne włączenie nadpisuje poprzednie (jedno na użytkownika).
/// Puste <see cref="SubcategoryIds"/> = cała kategoria, brak <see cref="CategoryId"/> = wszystkie kategorie.
/// <see cref="LocationConsent"/> – zgoda na użycie pozycji, wyrażana przy każdym włączeniu (bez niej 400).
/// </summary>
public sealed record StartPresence : ICommand
{
    [JsonIgnore] public Guid UserId { get; init; }

    public LocationDto? Position { get; init; }
    public double RadiusKm { get; init; } = 5;
    public Guid? CategoryId { get; init; }
    public IReadOnlyList<Guid>? SubcategoryIds { get; init; }
    public double Hours { get; init; } = 2;
    public bool LocationConsent { get; init; }
}

/// <summary>
/// Nowa pozycja, póki aplikacja jest otwarta. Zapis najwyżej raz na minutę i tylko po przesunięciu o ponad 200 m –
/// częstsze / drobniejsze zmiany są pomijane (bez błędu).
/// </summary>
public sealed record MovePresence : ICommand
{
    [JsonIgnore] public Guid UserId { get; init; }

    public LocationDto? Position { get; init; }
}

/// <summary>Koniec dostępności – wiersz z pozycją jest usuwany (nie trzymamy historii). Brak dostępności = nic.</summary>
public sealed record StopPresence(Guid UserId) : ICommand;

/// <summary>
/// „Wracam teraz trasą do domu (2 h)”: zapisany alert działa od teraz przez <see cref="Hours"/> (0,5–8) bez względu
/// na harmonogram dni / godzin (cisza nocna nadal obowiązuje). Wyłączony alert zostaje włączony.
/// </summary>
public sealed record ActivateAlertNow : ICommand
{
    [JsonIgnore] public Guid AlertId { get; init; }
    [JsonIgnore] public Guid UserId { get; init; }

    public double Hours { get; init; } = 2;
}
