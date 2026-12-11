using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/giveaway")]
[Produces("application/json")]
public sealed class GiveawayController(
    IGiveawayFeature giveawayFeature,
    IPointsSystem pointsSystem,
    ITwitchEventsBonus twitchEventsBonus,
    IBonusTickets bonusTickets,
    IViewerFeature viewerFeature,
    IServiceBackbone serviceBackbone,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(GiveawayStateDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GiveawayStateDto>> GetState()
    {
        var enabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.GiveawayFeature);
        var bonusEnabled = featureRuntimeCoordinator.IsEnabled(FeatureKeys.BonusTickets);

        var bonusPointName = "Points";
        var alreadyClaimed = false;
        if (bonusEnabled)
        {
            var bonusPt = await pointsSystem.GetPointTypeForGame(BonusTickets.GAMENAME);
            if (!string.IsNullOrWhiteSpace(bonusPt?.Name))
            {
                bonusPointName = bonusPt.Name;
            }
            var bonusUserId = User.GetTwitchUserId();
            if (!string.IsNullOrWhiteSpace(bonusUserId))
            {
                alreadyClaimed = await bonusTickets.DidUserRedeemBonus(bonusUserId);
            }
        }

        if (!enabled)
        {
            return Ok(new GiveawayStateDto(
                FeatureEnabled: false,
                IsClosed: true,
                PointTypeName: "Tickets",
                BroadcasterName: serviceBackbone.BroadcasterName,
                Prize: string.Empty,
                ImageUrl: null,
                PrizeAdditionalDetailsHtml: string.Empty,
                EntrantsCount: 0,
                EntriesCount: 0,
                TwitchEventsBonusEnabled: false,
                TicketsPerSub: 0,
                BitsPer100: 0,
                PassiveEarningsHtml: string.Empty,
                RulesHtml: string.Empty,
                CooldownsHtml: string.Empty,
                TermsHtml: string.Empty,
                Bonus: new GiveawayBonusDto(bonusEnabled, bonusPointName, serviceBackbone.IsOnline, alreadyClaimed),
                ViewerEntry: null));
        }

        var pointType = await pointsSystem.GetPointTypeForGame("GiveawayFeature");
        var pointTypeName = string.IsNullOrWhiteSpace(pointType?.Name) ? "Tickets" : pointType.Name;
        var pointsPerEntry = await giveawayFeature.GetPointsPerEntry();

        var prize = await giveawayFeature.GetPrize();
        var imageUrl = await giveawayFeature.GetImageUrl();
        var prizeDetails = (await giveawayFeature.GetPrizeAdditionalDetails()).Trim();
        var entries = await giveawayFeature.GetEntriesCount();
        var entrants = await giveawayFeature.GetEntrantsCount();
        var ticketsPerSub = await twitchEventsBonus.GetPointsPerSub();
        var bitsPerPoint = await twitchEventsBonus.GetBitsPerPoint();
        var bitsPer100 = bitsPerPoint > 0 ? (int)(100 * bitsPerPoint) : 0;

        var rawPassive = await giveawayFeature.GetPassiveEarnings();
        var passive = PassivePointsTemplateReplacer.ReplaceVariables(rawPassive, pointType, pointsPerEntry);
        var rules = await giveawayFeature.GetRules();
        var cooldowns = await giveawayFeature.GetCooldowns();
        var terms = await giveawayFeature.GetTerms();

        GiveawayViewerEntryDto? viewerEntry = null;
        if (User.Identity?.IsAuthenticated == true)
        {
            viewerEntry = await BuildViewerEntryAsync(pointsPerEntry);
        }

        return Ok(new GiveawayStateDto(
            FeatureEnabled: true,
            IsClosed: giveawayFeature.IsClosed(),
            PointTypeName: pointTypeName,
            BroadcasterName: serviceBackbone.BroadcasterName,
            Prize: prize,
            ImageUrl: string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl,
            PrizeAdditionalDetailsHtml: GitHubMarkdownRenderer.RenderToHtml(prizeDetails, safe: false),
            EntrantsCount: entrants,
            EntriesCount: entries,
            TwitchEventsBonusEnabled: featureRuntimeCoordinator.IsEnabled(FeatureKeys.TwitchEventsBonus),
            TicketsPerSub: ticketsPerSub,
            BitsPer100: bitsPer100,
            PassiveEarningsHtml: GitHubMarkdownRenderer.RenderToHtml(passive, safe: false),
            RulesHtml: GitHubMarkdownRenderer.RenderToHtml(rules, safe: false),
            CooldownsHtml: GitHubMarkdownRenderer.RenderToHtml(cooldowns, safe: false),
            TermsHtml: GitHubMarkdownRenderer.RenderToHtml(terms, safe: false),
            Bonus: new GiveawayBonusDto(bonusEnabled, bonusPointName, serviceBackbone.IsOnline, alreadyClaimed),
            ViewerEntry: viewerEntry));
    }

    [HttpPost("entries")]
    [Authorize]
    [ProducesResponseType(typeof(EnterGiveawayResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EnterGiveawayResponseDto>> EnterGiveaway([FromBody] EnterGiveawayRequest request)
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.GiveawayFeature))
        {
            return Problem(
                title: "Giveaways disabled",
                detail: "Giveaways are currently disabled by the streamer.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (giveawayFeature.IsClosed())
        {
            return Problem(
                title: "Giveaway closed",
                detail: "Giveaway is currently closed.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (request.Amount < 1 || request.Amount > 1_000_000)
        {
            return Problem(
                title: "Invalid entry amount",
                detail: "Please enter a valid amount between 1 and 1,000,000.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Problem(
                title: "Session missing user id",
                detail: "Please sign out and sign back in.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await giveawayFeature.EnterByUserId(userId, request.Amount.ToString(), true);
        if (result.IsFailure)
        {
            return Problem(
                title: "Unable to enter giveaway",
                detail: result.Error?.Message ?? "Unable to enter giveaway.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var pointsPerEntry = await giveawayFeature.GetPointsPerEntry();
        var viewerEntry = await BuildViewerEntryAsync(pointsPerEntry);
        var entrants = await giveawayFeature.GetEntrantsCount();
        var entries = await giveawayFeature.GetEntriesCount();

        return Ok(new EnterGiveawayResponseDto(result.Value ?? "Entered giveaway!", viewerEntry, entrants, entries));
    }

    [HttpPost("bonus-claim")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ClaimBonus()
    {
        if (!featureRuntimeCoordinator.IsEnabled(FeatureKeys.BonusTickets))
        {
            return Problem(
                title: "Bonus tickets disabled",
                detail: "Bonus tickets are currently disabled.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (!serviceBackbone.IsOnline)
        {
            return Problem(
                title: "Stream offline",
                detail: "Stream is currently offline. Come back when live!",
                statusCode: StatusCodes.Status409Conflict);
        }

        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Unable to resolve your user id.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        if (await bonusTickets.DidUserRedeemBonus(userId))
        {
            return Problem(
                title: "Already claimed",
                detail: "Bonus already claimed for this stream.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var awarded = await bonusTickets.RedeemBonus(userId);
        if (!awarded)
        {
            return Problem(
                title: "Bonus claim failed",
                detail: "Unable to award bonus points right now. You may have already claimed or your viewer account could not be found.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return NoContent();
    }

    private async Task<GiveawayViewerEntryDto> BuildViewerEntryAsync(int pointsPerEntry)
    {
        var userId = User.GetTwitchUserId();
        if (string.IsNullOrWhiteSpace(userId) || await viewerFeature.GetViewerByUserId(userId) == null)
        {
            return new GiveawayViewerEntryDto(0, 0, pointsPerEntry, 0, StaleSession: true);
        }

        var available = (await pointsSystem.GetUserPointsByUserIdAndGame(userId, "GiveawayFeature")).Points;
        var userEntries = await giveawayFeature.GetEntriesCountByUserId(userId);
        var maxAffordable = pointsPerEntry > 0 ? available / pointsPerEntry : 0;

        return new GiveawayViewerEntryDto(available, userEntries, pointsPerEntry, maxAffordable, StaleSession: false);
    }
}
