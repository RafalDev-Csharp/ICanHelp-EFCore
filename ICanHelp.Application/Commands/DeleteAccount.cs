using System.Text.Json.Serialization;
using ICanHelp.Application.Abstractions;

namespace ICanHelp.Application.Commands;

/// <summary>
/// Usunięcie własnego konta (RODO), potwierdzone hasłem – skradziony token dostępu nie wystarczy.
/// Dane osobowe znikają, konto zostaje jako „Konto usunięte” (historia drugiej strony). Nie da się cofnąć.
/// </summary>
public sealed record DeleteAccount : ICommand
{
    /// <summary>Z tokenu – ustawia kontroler.</summary>
    [JsonIgnore]
    public Guid UserId { get; init; }

    public string Password { get; init; } = string.Empty;
}
