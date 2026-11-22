using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Application.Accounts;

/// <summary>
/// Usunięcie konta (RODO): kasuje dane, które dotyczą tylko tego użytkownika i nikomu innemu nie są potrzebne –
/// sesje (refresh tokeny), urządzenia push, alerty, jego powiadomienia i polubienia (także te, w których ktoś polubił
/// jego). Implementacja w Infrastructure (jedno <c>DELETE</c> na tabelę, w transakcji komendy).
/// Konto, ogłoszenia, oferty, wiadomości i oceny zostają – patrz <c>User.Delete</c> i
/// <c>Announcement.LeaveBeforeAccountDeletion</c>.
/// </summary>
public interface IPersonalDataEraser
{
    Task EraseAsync(UserId userId, CancellationToken cancellationToken = default);
}
