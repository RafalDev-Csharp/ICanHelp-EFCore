using ICanHelp.Application.Abstractions;
using ICanHelp.Application.Exceptions;
using ICanHelp.Application.Time;
using ICanHelp.Core.Entities.Alerts;
using ICanHelp.Core.Exceptions;
using ICanHelp.Core.Repositories;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Application.Commands.Handlers;

/// <summary>Włączenie dostępności: nowa albo nadpisanie istniejącej (także wygasłej, jeszcze nieusuniętej).</summary>
internal sealed class StartPresenceHandler(IAnnouncementAlertRepository alerts, ICategoryRepository categories,
    IUserRepository users, IUnitOfWork unitOfWork, IClock clock) : ICommandHandler<StartPresence>
{
    public Task HandleAsync(StartPresence command, CancellationToken cancellationToken = default)
        => unitOfWork.ExecuteAsync(async () =>
        {
            if (!command.LocationConsent)
            {
                throw new InvalidAlertException("Confirm that your position may be used (locationConsent).");
            }

            var position = (command.Position ?? throw new InvalidAlertException("Position is required.")).ToLocation();
            var userId = new UserId(command.UserId);
            var now = clock.UtcNow;
            var categoryId = command.CategoryId is { } category ? new Id(category) : null;
            var subcategoryIds = AlertMapping.ToIds(command.SubcategoryIds);
            var duration = PresenceMapping.ToDuration(command.Hours);

            await users.GetActiveOrThrowAsync(command.UserId, cancellationToken);
            if (categoryId is not null)
            {
                await categories.EnsureCategoryAsync(categoryId, subcategoryIds, cancellationToken);
            }

            var presence = await alerts.GetPresenceAsync(userId, cancellationToken);
            if (presence is null)
            {
                await alerts.AddAsync(AnnouncementAlert.StartPresence(Id.New(), userId, position, command.RadiusKm,
                    categoryId, subcategoryIds, duration, now), cancellationToken);
                return;
            }

            presence.RestartPresence(userId, position, command.RadiusKm, categoryId, subcategoryIds, duration, now);
        }, cancellationToken);
}

/// <summary>Nowa pozycja – domena decyduje, czy zapisać (raz na minutę, przesunięcie &gt; 200 m).</summary>
internal sealed class MovePresenceHandler(IAnnouncementAlertRepository alerts, IUnitOfWork unitOfWork, IClock clock)
    : ICommandHandler<MovePresence>
{
    public Task HandleAsync(MovePresence command, CancellationToken cancellationToken = default)
        => unitOfWork.ExecuteAsync(async () =>
        {
            var position = (command.Position ?? throw new InvalidAlertException("Position is required.")).ToLocation();
            var userId = new UserId(command.UserId);
            var now = clock.UtcNow;

            var presence = await alerts.GetActivePresenceOrThrowAsync(userId, now, cancellationToken);
            presence.MovePresence(userId, position, now);
        }, cancellationToken);
}

internal sealed class StopPresenceHandler(IAnnouncementAlertRepository alerts, IUnitOfWork unitOfWork)
    : ICommandHandler<StopPresence>
{
    public Task HandleAsync(StopPresence command, CancellationToken cancellationToken = default)
        => unitOfWork.ExecuteAsync(async () =>
        {
            if (await alerts.GetPresenceAsync(new UserId(command.UserId), cancellationToken) is { } presence)
            {
                alerts.Remove(presence);
            }
        }, cancellationToken);
}

internal sealed class ActivateAlertNowHandler(IAnnouncementAlertRepository alerts, IUnitOfWork unitOfWork,
    IClock clock) : ICommandHandler<ActivateAlertNow>
{
    public Task HandleAsync(ActivateAlertNow command, CancellationToken cancellationToken = default)
        => unitOfWork.ExecuteAsync(async () =>
        {
            var userId = new UserId(command.UserId);
            var alert = await alerts.GetOwnedOrThrowAsync(command.AlertId, userId, cancellationToken);

            alert.ActivateFor(userId, PresenceMapping.ToDuration(command.Hours), clock.UtcNow);
        }, cancellationToken);
}

internal static class PresenceMapping
{
    /// <summary>Godziny z komendy → czas trwania (zakres sprawdza domena).</summary>
    public static TimeSpan ToDuration(double hours)
        => double.IsFinite(hours) && Math.Abs(hours) <= 24 * 365
            ? TimeSpan.FromHours(hours)
            : throw new InvalidAlertException("Give the time in hours, e.g. 2.");

    /// <summary>Włączona i jeszcze nie wygasła dostępność albo 404.</summary>
    public static async Task<AnnouncementAlert> GetActivePresenceOrThrowAsync(this IAnnouncementAlertRepository alerts,
        UserId userId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var presence = await alerts.GetPresenceAsync(userId, cancellationToken);
        return presence is not null && !presence.IsExpiredAt(nowUtc) ? presence : throw new PresenceNotFoundException();
    }
}
