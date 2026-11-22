using ICanHelp.Application.Accounts;
using ICanHelp.Core.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace ICanHelp.Infrastructure.DAL;

/// <summary>
/// Usunięcie konta: jedno <c>DELETE</c> na tabelę z danymi tylko tego użytkownika. <c>ExecuteDeleteAsync</c> działa
/// od razu, ale na tym samym połączeniu i w tej samej transakcji co komenda (<see cref="SqlUnitOfWork"/>) – błąd
/// dalej cofa wszystko. Wiersze nie są śledzone przez EF, więc nic nie wraca przy <c>SaveChanges</c>.
/// </summary>
internal sealed class PersonalDataEraser(ICanHelpDbContext db) : IPersonalDataEraser
{
    public async Task EraseAsync(UserId userId, CancellationToken cancellationToken = default)
    {
        await db.RefreshTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.UserDevices.Where(d => d.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.AnnouncementAlerts.Where(a => a.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.Notifications.Where(n => n.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.LikedAnnouncements.Where(l => l.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.LikedUsers.Where(l => l.LikerId == userId || l.LikedId == userId).ExecuteDeleteAsync(cancellationToken);
    }
}
