using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Database.Bot.Models.Games;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/games/starship")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class StarshipHistoryAdminController(
    IStarshipExpeditionService expeditionService) : ControllerBase
{
    [HttpGet("history")]
    [ProducesResponseType(typeof(List<StarshipHistoryRowDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<StarshipHistoryRowDto>>> GetHistory(
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 200);
        var rows = await expeditionService.GetExpeditionHistoryAsync(clamped, cancellationToken);
        return Ok(rows.Select(ToHistoryRowDto).ToList());
    }

    [HttpGet("history/{expeditionId:guid}")]
    [ProducesResponseType(typeof(StarshipHistoryDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StarshipHistoryDetailDto>> GetHistoryDetail(Guid expeditionId, CancellationToken cancellationToken)
    {
        var snapshot = await expeditionService.GetExpeditionHistorySnapshotAsync(expeditionId, cancellationToken);
        if (snapshot == null)
        {
            return Problem(title: "Not found", detail: "Expedition history details were not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var rows = await expeditionService.GetExpeditionHistoryAsync(200, cancellationToken);
        var row = rows.FirstOrDefault(r => r.ExpeditionId == expeditionId);
        var rowDto = row != null ? ToHistoryRowDto(row) : ToHistoryRowDtoFromSnapshot(snapshot);
        return Ok(new StarshipHistoryDetailDto(rowDto, snapshot));
    }

    private static StarshipHistoryRowDto ToHistoryRowDto(StarshipExpeditionHistoryRow row) => new(
        row.ExpeditionId,
        row.ShipName,
        row.Seed,
        row.Status,
        row.ReturnReason,
        row.StartedBy,
        row.StartedAtUtc,
        row.EndedAtUtc,
        row.CompletedLegs,
        row.TotalLegs,
        row.CrewCount,
        row.EventsSucceeded,
        row.EventsFailed,
        row.HullRemaining,
        row.HullMaximum,
        row.SuppliesRemaining,
        row.TotalRewardsPaid);

    private static StarshipHistoryRowDto ToHistoryRowDtoFromSnapshot(StarshipExpeditionSnapshot snapshot)
    {
        var events = snapshot.CompletedEvents ?? [];
        var succeeded = events.Count(e => StarshipExpeditionNarrative.IsPositiveOutcome(e.OutcomeResult));
        var failed = events.Count(e => StarshipExpeditionNarrative.IsNegativeOutcome(e.OutcomeResult));
        var paid = (snapshot.BankedPayouts ?? []).Where(p => p.IsPaid).Sum(p => p.Amount);
        return new StarshipHistoryRowDto(
            snapshot.ExpeditionId,
            snapshot.Ship?.Name ?? "Starship",
            snapshot.Seed,
            snapshot.Status.ToString(),
            snapshot.ReturnReason,
            snapshot.StartedBy,
            snapshot.StartedAtUtc,
            snapshot.UpdatedAtUtc,
            snapshot.CurrentLeg,
            snapshot.LegCount,
            snapshot.Crew?.Count ?? 0,
            succeeded,
            failed,
            snapshot.ShipSystems?.Hull,
            snapshot.ShipSystems?.Rules.MaximumHull,
            snapshot.ShipSystems?.Supplies,
            paid);
    }
}
