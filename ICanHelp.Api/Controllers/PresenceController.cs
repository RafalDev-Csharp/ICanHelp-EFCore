using ICanHelp.Application.Abstractions;
using ICanHelp.Application.Commands;
using ICanHelp.Application.DTO;
using ICanHelp.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ICanHelp.Api.Controllers;

/// <summary>
/// Krok 16, „jestem w okolicy”: dostępność na żądanie zamiast śledzenia. Użytkownik sam ją włącza (pozycja, promień,
/// kategorie, 0,5–8 h) i przez ten czas dostaje powiadomienia o nowych ogłoszeniach w pobliżu. Przechowujemy tylko
/// ostatnią pozycję z czasem wygaśnięcia – bez historii; wygasłe są usuwane w tle. Pozycję widzi tylko jej właściciel.
/// </summary>
[Route("api/me/presence")]
[Authorize]
public sealed class PresenceController : ApiController
{
    /// <summary>Moja dostępność; nie włączona albo już wygasła → 404.</summary>
    [HttpGet]
    [ProducesResponseType<PresenceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PresenceDto>> Get(
        [FromServices] IQueryHandler<GetMyPresence, PresenceDto?> handler,
        CancellationToken cancellationToken)
        => OkOrNotFound(await handler.HandleAsync(new GetMyPresence { UserId = CurrentUserId }, cancellationToken));

    /// <summary>
    /// Włącza dostępność (ponownie – nadpisuje pozycję, promień, kategorie i czas). Wymaga <c>locationConsent: true</c>
    /// (zgoda przy każdym włączeniu). Odpowiedź: otwarte ogłoszenia z ostatnich 24 h w promieniu, od najbliższych
    /// (z <c>distanceKm</c>) – do pokazania od razu, bez powiadomień. <c>limit</c> 1–100, domyślnie 20.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<IReadOnlyList<AnnouncementDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AnnouncementDto>>> Start(
        [FromBody] StartPresence command,
        [FromServices] ICommandHandler<StartPresence> handler,
        [FromServices] IQueryHandler<GetPresenceNearby, IReadOnlyList<AnnouncementDto>?> nearby,
        CancellationToken cancellationToken,
        [FromQuery] int limit = 20)
    {
        await handler.HandleAsync(command with { UserId = CurrentUserId }, cancellationToken);

        return Ok(await nearby.HandleAsync(new GetPresenceNearby { UserId = CurrentUserId, Limit = limit },
            cancellationToken) ?? []);
    }

    /// <summary>
    /// Nowa pozycja, póki aplikacja jest otwarta. Zapis najwyżej raz na minutę i tylko po przesunięciu o ponad
    /// 200 m – inaczej też 204, ale bez zapisu. Brak / wygasła dostępność → 404.
    /// </summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Move(
        [FromBody] MovePresence command,
        [FromServices] ICommandHandler<MovePresence> handler,
        CancellationToken cancellationToken)
        => Send(command with { UserId = CurrentUserId }, handler, cancellationToken);

    /// <summary>Koniec dostępności – pozycja jest usuwana. Gdy nie była włączona – też 204.</summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<IActionResult> Stop(
        [FromServices] ICommandHandler<StopPresence> handler,
        CancellationToken cancellationToken)
        => Send(new StopPresence(CurrentUserId), handler, cancellationToken);

    /// <summary>Ogłoszenia w okolicy teraz (jak odpowiedź na włączenie) – np. po powrocie do aplikacji. Brak → 404.</summary>
    [HttpGet("nearby")]
    [ProducesResponseType<IReadOnlyList<AnnouncementDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<AnnouncementDto>>> Nearby(
        [FromServices] IQueryHandler<GetPresenceNearby, IReadOnlyList<AnnouncementDto>?> handler,
        CancellationToken cancellationToken,
        [FromQuery] int limit = 20)
        => OkOrNotFound(await handler.HandleAsync(
            new GetPresenceNearby { UserId = CurrentUserId, Limit = limit }, cancellationToken));
}
