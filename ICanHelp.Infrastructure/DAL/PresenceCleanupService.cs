using ICanHelp.Application.Time;
using ICanHelp.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ICanHelp.Infrastructure.DAL;

/// <summary>
/// Krok 16: co <see cref="Interval"/> usuwa wygasłe dostępności („jestem w okolicy”) – nie trzymamy historii pozycji.
/// Wygasłe i tak nie dają powiadomień (zapytania pomijają <c>ExpiresAt &lt;= teraz</c>), tu chodzi o dane osobowe.
/// </summary>
internal sealed class PresenceCleanupService(IServiceScopeFactory scopes, IClock clock,
    ILogger<PresenceCleanupService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        try
        {
            do
            {
                try
                {
                    var removed = await RemoveExpiredAsync(stoppingToken);
                    if (removed > 0)
                    {
                        logger.LogInformation("Removed {Count} expired availabilities (jestem w okolicy).", removed);
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // Np. baza chwilowo niedostępna (darmowa baza Azure po pauzie) – spróbujemy w następnej rundzie.
                    logger.LogError(exception, "Removing expired availabilities failed.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Aplikacja się zatrzymuje.
        }
    }

    internal async Task<int> RemoveExpiredAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ICanHelpDbContext>();
        var now = clock.UtcNow;

        return await db.AnnouncementAlerts
            .Where(a => a.Kind == AlertKind.Presence && a.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
