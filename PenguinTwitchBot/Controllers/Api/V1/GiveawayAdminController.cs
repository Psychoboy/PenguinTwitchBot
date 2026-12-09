using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Core.Database;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Models.Giveaway;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record GiveawayWinnerAdminDto(
    Guid Id,
    string Username,
    DateTime WinningDateUtc,
    string Prize,
    string PrizeTier,
    bool IsFollowing,
    string Email,
    string ClaimedBy);

public sealed record GiveawayDrawStateDto(
    string Prize,
    string? ImageUrl,
    string? PointTypeName,
    IReadOnlyList<GiveawayWinnerAdminDto> PastWinners);

public sealed record GiveawayPointTypeOptionDto(Guid Id, string Name);

public sealed record GiveawayFairnessRowDto(
    string Username,
    long Tickets,
    decimal ExpectedPercent,
    decimal ObservedPercent,
    decimal AbsoluteDeltaPercent);

public sealed record GiveawayFairnessReportDto(
    DateTime GeneratedAtUtc,
    int Iterations,
    long TotalTickets,
    decimal MaxAbsoluteDeltaPercent,
    IReadOnlyList<GiveawayFairnessRowDto> Results);

public sealed record GiveawaySettingsAdminDto(
    string Prize,
    string? ImageUrl,
    string? PrizeTier,
    string? PrizeAdditionalDetails,
    string Rules,
    string Cooldowns,
    string Terms,
    string PassiveEarnings,
    bool MonteCarloEnabled,
    int PointsPerEntry,
    Guid? SelectedPointTypeId,
    IReadOnlyList<GiveawayPointTypeOptionDto> AvailablePointTypes,
    IReadOnlyList<GiveawayFairnessReportDto> MonteCarloReports);

public sealed record SaveGiveawayPrizeRequest(
    string Prize,
    string? ImageUrl,
    string? PrizeTier,
    string? PrizeAdditionalDetails);

public sealed record SaveGiveawayEntrySettingsRequest(
    int PointsPerEntry,
    Guid? PointTypeId);

public sealed record SaveGiveawayMarkdownSectionRequest(string Content);
public sealed record SaveGiveawayMonteCarloRequest(bool Enabled);
public sealed record RunGiveawayMonteCarloRequest(int Iterations = 100000);

public sealed record UpdateGiveawayWinnerRequest(
    string Prize,
    string PrizeTier,
    string Email,
    string ClaimedBy);

public sealed record GiveawayExclusionDto(
    Guid Id,
    string Username,
    DateTime? ExpireDateTimeUtc,
    string? Reason);

public sealed record CreateGiveawayExclusionRequest(
    string Username,
    DateTime? ExpireDateTimeUtc,
    string? Reason);

[ApiController]
[Route("api/v1/giveaway/admin")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class GiveawayAdminController(
    IGiveawayFeature giveawayFeature,
    IDatabaseTools databaseTools,
    IPointsSystem pointsSystem) : ControllerBase
{
    [HttpGet("draw")]
    [ProducesResponseType(typeof(GiveawayDrawStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GiveawayDrawStateDto>> GetDrawState()
    {
        var pastWinners = await giveawayFeature.PastWinners();
        var prize = await giveawayFeature.GetPrize();
        var imageUrl = await giveawayFeature.GetImageUrl();
        var pointType = await pointsSystem.GetPointTypeForGame("GiveawayFeature");
        return Ok(new GiveawayDrawStateDto(
            prize ?? string.Empty,
            imageUrl,
            pointType?.Name,
            pastWinners.Select(MapWinner).ToList()));
    }

    [HttpPost("draw")]
    [ProducesResponseType(typeof(GiveawayDrawStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GiveawayDrawStateDto>> Draw()
    {
        var beforeIds = (await giveawayFeature.PastWinners()).Select(w => w.Id).ToHashSet();
        await giveawayFeature.Draw();
        var afterWinners = await giveawayFeature.PastWinners();
        if (!afterWinners.Any(w => !beforeIds.Contains(w.Id)))
        {
            return Problem(
                title: "No eligible entries",
                detail: "No eligible entries were available for the giveaway draw.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var prize = await giveawayFeature.GetPrize();
        var imageUrl = await giveawayFeature.GetImageUrl();
        var pointType = await pointsSystem.GetPointTypeForGame("GiveawayFeature");
        return Ok(new GiveawayDrawStateDto(
            prize ?? string.Empty,
            imageUrl,
            pointType?.Name,
            afterWinners.Select(MapWinner).ToList()));
    }

    [HttpPost("close")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Close()
    {
        await giveawayFeature.Close();
        return NoContent();
    }

    [HttpPost("open")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Open()
    {
        await giveawayFeature.Open();
        return NoContent();
    }

    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reset([FromQuery] bool backup = false)
    {
        if (backup)
        {
            await databaseTools.Backup();
        }
        await giveawayFeature.Reset();
        await pointsSystem.RemoveAllPointsForGame("GiveawayFeature");
        return NoContent();
    }

    [HttpGet("settings")]
    [ProducesResponseType(typeof(GiveawaySettingsAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GiveawaySettingsAdminDto>> GetSettings()
    {
        var prize = await giveawayFeature.GetPrize();
        var imageUrl = await giveawayFeature.GetImageUrl();
        var tier = await giveawayFeature.GetPrizeTier();
        var details = await giveawayFeature.GetPrizeAdditionalDetails();
        var rules = await giveawayFeature.GetRules();
        var cooldowns = await giveawayFeature.GetCooldowns();
        var terms = await giveawayFeature.GetTerms();
        var passive = await giveawayFeature.GetPassiveEarnings();
        var mcEnabled = await giveawayFeature.GetMonteCarloFairnessEnabled();
        var reports = await giveawayFeature.GetMonteCarloFairnessReports();
        var pointsPerEntry = await giveawayFeature.GetPointsPerEntry();
        var pointTypes = await pointsSystem.GetPointTypes();
        var selectedPt = await pointsSystem.GetPointTypeForGame("GiveawayFeature");

        return Ok(new GiveawaySettingsAdminDto(
            prize ?? string.Empty,
            imageUrl,
            tier,
            details,
            rules ?? string.Empty,
            cooldowns ?? string.Empty,
            terms ?? string.Empty,
            passive ?? string.Empty,
            mcEnabled,
            pointsPerEntry,
            selectedPt?.Id,
            pointTypes.Select(pt => new GiveawayPointTypeOptionDto(pt.Id, pt.Name)).ToList(),
            reports.Select(MapReport).ToList()));
    }

    [HttpPut("settings/prize")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SavePrize([FromBody] SaveGiveawayPrizeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Prize))
        {
            return Problem(title: "Prize required", detail: "Prize name is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        await giveawayFeature.SetPrize(request.Prize);
        await giveawayFeature.SetImageUrl(request.ImageUrl);
        await giveawayFeature.SetPrizeTier(request.PrizeTier);
        await giveawayFeature.SetPrizeAdditionalDetails(request.PrizeAdditionalDetails);
        return NoContent();
    }

    [HttpPut("settings/entry")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveEntrySettings([FromBody] SaveGiveawayEntrySettingsRequest request)
    {
        await giveawayFeature.SetPointsPerEntry(Math.Max(1, request.PointsPerEntry));
        if (request.PointTypeId.HasValue && request.PointTypeId.Value != Guid.Empty)
        {
            await pointsSystem.SetPointTypeForGame("GiveawayFeature", request.PointTypeId.Value);
        }

        return NoContent();
    }

    [HttpPut("settings/rules")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveRules([FromBody] SaveGiveawayMarkdownSectionRequest request)
    {
        await giveawayFeature.SetRules(request.Content ?? string.Empty);
        return NoContent();
    }

    [HttpPut("settings/cooldowns")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveCooldowns([FromBody] SaveGiveawayMarkdownSectionRequest request)
    {
        await giveawayFeature.SetCooldowns(request.Content ?? string.Empty);
        return NoContent();
    }

    [HttpPut("settings/terms")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveTerms([FromBody] SaveGiveawayMarkdownSectionRequest request)
    {
        await giveawayFeature.SetTerms(request.Content ?? string.Empty);
        return NoContent();
    }

    [HttpPut("settings/passive-earnings")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SavePassiveEarnings([FromBody] SaveGiveawayMarkdownSectionRequest request)
    {
        await giveawayFeature.SetPassiveEarnings(request.Content ?? string.Empty);
        return NoContent();
    }

    [HttpPut("settings/monte-carlo")]
    [ProducesResponseType(typeof(SaveGiveawayMonteCarloRequest), StatusCodes.Status200OK)]
    public async Task<ActionResult<SaveGiveawayMonteCarloRequest>> SaveMonteCarlo([FromBody] SaveGiveawayMonteCarloRequest request)
    {
        await giveawayFeature.SetMonteCarloFairnessEnabled(request.Enabled);
        var persisted = await giveawayFeature.GetMonteCarloFairnessEnabled();
        return Ok(new SaveGiveawayMonteCarloRequest(persisted));
    }

    [HttpPost("fairness/run")]
    [ProducesResponseType(typeof(GiveawayFairnessReportDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GiveawayFairnessReportDto>> RunFairnessReport([FromBody] RunGiveawayMonteCarloRequest request)
    {
        var iterations = Math.Clamp(request.Iterations, 1000, 2_000_000);
        var report = await giveawayFeature.RunMonteCarloFairnessReport(iterations);
        if (report == null)
        {
            return Problem(
                title: "No entries",
                detail: "No eligible entries available to build a fairness report.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return Ok(MapReport(report));
    }

    [HttpGet("winners")]
    [ProducesResponseType(typeof(IReadOnlyList<GiveawayWinnerAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GiveawayWinnerAdminDto>>> GetWinners()
    {
        var winners = await giveawayFeature.PastWinners();
        return Ok(winners.Select(MapWinner).ToList());
    }

    [HttpPut("winners/{id:guid}")]
    [ProducesResponseType(typeof(GiveawayWinnerAdminDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GiveawayWinnerAdminDto>> UpdateWinner(Guid id, [FromBody] UpdateGiveawayWinnerRequest request)
    {
        var winners = await giveawayFeature.GetPastWinnersOrThrowAsync();
        var existing = winners.FirstOrDefault(w => w.Id == id);
        if (existing == null)
        {
            return Problem(title: "Not found", detail: "Giveaway winner record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        existing.Prize = request.Prize ?? string.Empty;
        existing.PrizeTier = request.PrizeTier ?? string.Empty;
        existing.Email = request.Email ?? string.Empty;
        existing.ClaimedBy = request.ClaimedBy ?? string.Empty;

        await giveawayFeature.UpdateWinner(existing);
        return Ok(MapWinner(existing));
    }

    [HttpGet("exclusions")]
    [ProducesResponseType(typeof(IReadOnlyList<GiveawayExclusionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GiveawayExclusionDto>>> GetExclusions()
    {
        var items = await giveawayFeature.GetAllExclusions();
        return Ok(items.Select(MapExclusion).ToList());
    }

    [HttpPost("exclusions")]
    [ProducesResponseType(typeof(GiveawayExclusionDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<GiveawayExclusionDto>> AddExclusion([FromBody] CreateGiveawayExclusionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username))
        {
            return Problem(title: "Username required", detail: "Username is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var entity = new GiveawayExclusion
        {
            Username = request.Username.Trim(),
            ExpireDateTime = request.ExpireDateTimeUtc,
            Reason = request.Reason?.Trim()
        };

        await giveawayFeature.AddExclusion(entity);
        return StatusCode(StatusCodes.Status201Created, MapExclusion(entity));
    }

    [HttpDelete("exclusions/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteExclusion(Guid id)
    {
        var all = await giveawayFeature.GetAllExclusions();
        var match = all.FirstOrDefault(e => e.Id == id);
        if (match == null)
        {
            return Problem(title: "Not found", detail: "Exclusion not found.", statusCode: StatusCodes.Status404NotFound);
        }

        await giveawayFeature.DeleteExclusion(match);
        return NoContent();
    }

    private static GiveawayWinnerAdminDto MapWinner(GiveawayWinner w) =>
        new(
            w.Id,
            w.Username,
            DateTime.SpecifyKind(w.WinningDate, DateTimeKind.Utc),
            w.Prize,
            w.PrizeTier,
            w.IsFollowing,
            w.Email,
            w.ClaimedBy);

    private static GiveawayFairnessReportDto MapReport(GiveawayFairnessReport r) =>
        new(
            DateTime.SpecifyKind(r.GeneratedAtUtc, DateTimeKind.Utc),
            r.Iterations,
            r.TotalTickets,
            r.MaxAbsoluteDeltaPercent,
            r.Results.Select(row => new GiveawayFairnessRowDto(
                row.Username,
                row.Tickets,
                row.ExpectedPercent,
                row.ObservedPercent,
                row.AbsoluteDeltaPercent)).ToList());

    private static GiveawayExclusionDto MapExclusion(GiveawayExclusion e) =>
        new(
            e.Id,
            e.Username,
            e.ExpireDateTime.HasValue ? DateTime.SpecifyKind(e.ExpireDateTime.Value, DateTimeKind.Utc) : null,
            e.Reason);
}
