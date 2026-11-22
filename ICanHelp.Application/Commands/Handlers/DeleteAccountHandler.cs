using ICanHelp.Application.Abstractions;
using ICanHelp.Application.Accounts;
using ICanHelp.Application.Exceptions;
using ICanHelp.Application.Security;
using ICanHelp.Application.Time;
using ICanHelp.Core.Repositories;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Application.Commands.Handlers;

/// <summary>
/// Usunięcie konta (RODO) w jednej transakcji: hasło → ogłoszenia, które jeszcze na niego czekają (trwające zlecenie
/// blokuje usunięcie – 409; swoje otwarte anulowane, oczekujące oferty wycofane) → dane tylko jego (sesje, urządzenia,
/// alerty, powiadomienia, polubienia) → anonimizacja konta. Coś się nie uda – nic się nie zmienia.
/// </summary>
internal sealed class DeleteAccountHandler(IUserRepository users, IAnnouncementRepository announcements,
    IPersonalDataEraser personalData, IPasswordManager passwordManager, IUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<DeleteAccount>
{
    public async Task HandleAsync(DeleteAccount command, CancellationToken cancellationToken = default)
    {
        await unitOfWork.ExecuteAsync(async () =>
        {
            var user = await users.GetByIdAsync(new UserId(command.UserId), cancellationToken);
            if (user is null || user.IsDeleted)
            {
                throw new UserNotFoundException(command.UserId);
            }

            if (string.IsNullOrEmpty(command.Password) || !passwordManager.Validate(command.Password, user.PasswordHash))
            {
                throw new WrongPasswordException();
            }

            var now = clock.UtcNow;
            foreach (var announcement in await announcements.GetUnfinishedInvolvingAsync(user.Id, cancellationToken))
            {
                announcement.LeaveBeforeAccountDeletion(user.Id, now);
            }

            await personalData.EraseAsync(user.Id, cancellationToken);
            user.Delete(now);
        }, cancellationToken);
    }
}
