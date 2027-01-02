using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Games.Platform;
using PenguinTwitchBot.Bot.Commands.Games.Starship;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Database.Bot.Models.Overlay;
using PenguinTwitchBot.Database.Repository;
using System.Text.Json;
using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;

using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Streamer, Editor")]
    public class OverlayController : ControllerBase
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IFishingService _fishingService;
        private readonly IStreamTimerService _streamTimerService;
        private readonly ICounterService _counterService;
        private readonly IDeathCounterService _deathCounterService;
        private readonly ILogger<OverlayController> _logger;
        private readonly MediaUploadService? _mediaUploadService;

        public OverlayController(
            IUnitOfWork unitOfWork,
            IFishingService fishingService,
            IStreamTimerService streamTimerService,
            ICounterService counterService,
            IDeathCounterService deathCounterService,
            IStarshipExpeditionService starshipExpeditionService,
            ILogger<OverlayController> logger,
            MediaUploadService? mediaUploadService = null,
            IPlatformRouletteService? platformRouletteService = null)
        {
            _unitOfWork = unitOfWork;
            _fishingService = fishingService;
            _streamTimerService = streamTimerService;
            _counterService = counterService;
            _deathCounterService = deathCounterService;
            _starshipExpeditionService = starshipExpeditionService;
            _logger = logger;
            _mediaUploadService = mediaUploadService;
            _platformRouletteService = platformRouletteService;
        }

        private readonly IPlatformRouletteService? _platformRouletteService;

        private readonly IStarshipExpeditionService _starshipExpeditionService;

        /// <summary>
        /// Returns the overlay layout config for the compositor page.
        /// Called by overlay.html on load.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("config")]
        public async Task<IActionResult> GetConfig([FromQuery] string? layout = null)
        {
            OverlayLayout? overlayLayout = null;

            if (!string.IsNullOrWhiteSpace(layout))
                overlayLayout = await _unitOfWork.OverlayLayouts.GetByNameAsync(layout);

            overlayLayout ??= await _unitOfWork.OverlayLayouts.GetDefaultAsync();

            if (overlayLayout == null)
                return Ok(new OverlayConfigResponse("Default", 1920, 1080, []));

            var globalFireworksCap = await FireworksQueueDefaults.GetGlobalMaxQueuedBurstsAsync(_unitOfWork);
            var widgets = overlayLayout.Widgets
                .Select(w => (Widget: w, Definition: WidgetRegistry.Find(w.WidgetType)))
                .Where(x => x.Definition != null)
                .Select(x =>
                {
                    var w = x.Widget;
                    var sourcePath = BuildSourcePath(x.Definition!.SourcePath, w.CustomSettings);
                    if (w.WidgetType.Equals("fireworks", StringComparison.OrdinalIgnoreCase))
                    {
                        sourcePath = QueryHelpers.AddQueryString(
                            sourcePath,
                            "defaultMaxQueuedBursts",
                            globalFireworksCap.ToString(CultureInfo.InvariantCulture));
                    }
                    return new OverlayWidgetResponse(
                        w.Id,
                        w.WidgetType,
                        sourcePath,
                        w.IsEnabled,
                        w.X,
                        w.Y,
                        w.Width,
                        w.Height,
                        w.ZIndex
                    );
                })
                .ToList();

            return Ok(new OverlayConfigResponse(overlayLayout.Name, overlayLayout.CanvasWidth, overlayLayout.CanvasHeight, widgets));
        }

        [AllowAnonymous]
        [HttpGet("starship-state")]
        public async Task<IActionResult> GetStarshipState()
        {
            var cancellationToken = HttpContext.RequestAborted;
            var snapshot = await _starshipExpeditionService.GetSnapshotAsync(cancellationToken);
            var state = snapshot == null ? null : StarshipExpeditionOverlaySnapshot.From(snapshot, mediaUploadService: _mediaUploadService);
            var appearance = await _starshipExpeditionService.GetAppearanceAsync(cancellationToken);
            return Ok(new { type = "expedition_state", snapshot = state, appearance });
        }

        [AllowAnonymous]
        [HttpGet("platform-state")]
        public async Task<IActionResult> GetPlatformState([FromQuery] string? key, [FromServices] IOverlaySecurityService overlaySecurityService)
        {
            if (_platformRouletteService == null) return NotFound();
            if (!await overlaySecurityService.ValidateKeyAsync(key)) return Unauthorized();
            return Ok(await _platformRouletteService.GetOverlayStateAsync());
        }

        [AllowAnonymous]
        [HttpGet("emote-effects-state")]
        public async Task<IActionResult> GetEmoteEffectsState(
            [FromQuery] string? key,
            [FromServices] IOverlaySecurityService overlaySecurityService,
            [FromServices] Bot.Overlay.EmoteEffects.IEmoteEffectsService emoteEffects)
        {
            if (!await overlaySecurityService.ValidateKeyAsync(key)) return Unauthorized();
            return Ok(emoteEffects.SettingsPayload(await emoteEffects.GetSettingsAsync()));
        }

        [AllowAnonymous]
        [HttpGet("vote-state")]
        public async Task<IActionResult> GetVoteState(
            [FromQuery] Bot.Overlay.TwitchVotes.TwitchVoteKind kind,
            [FromQuery] string? key,
            [FromServices] IOverlaySecurityService overlaySecurityService,
            [FromServices] Bot.Overlay.TwitchVotes.ITwitchVoteService votes)
        {
            if (!await overlaySecurityService.ValidateKeyAsync(key)) return Unauthorized();
            return Ok(votes.GetSnapshot(kind));
        }

        /// <summary>Returns all layouts (names + ids) for the editor UI.</summary>
        [HttpGet("layouts")]
        public async Task<IActionResult> GetLayouts()
        {
            var layouts = await _unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync();
            return Ok(layouts.Select(l => new OverlayLayoutSummary(l.Id, l.Name, l.IsDefault)));
        }

        /// <summary>Returns a single layout with all widgets for the editor.</summary>
        [HttpGet("layouts/{id:guid}")]
        public async Task<IActionResult> GetLayout(Guid id)
        {
            var layout = await _unitOfWork.OverlayLayouts.GetByIdWithWidgetsAsync(id);
            if (layout == null) return NotFound();
            return Ok(layout);
        }

        /// <summary>Creates a new layout.</summary>
        [HttpPost("layouts")]
        public async Task<IActionResult> CreateLayout([FromBody] CreateLayoutRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return BadRequest("Name is required.");

            // If this is the first layout, make it the default
            var existing = await _unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync();
            var isFirst = existing.Count == 0;

            var layout = new OverlayLayout
            {
                Name = request.Name,
                IsDefault = isFirst || request.IsDefault
            };

            // If setting as default, clear other defaults
            if (layout.IsDefault)
            {
                foreach (var l in existing.Where(l => l.IsDefault))
                {
                    l.IsDefault = false;
                    _unitOfWork.OverlayLayouts.Update(l);
                }
            }

            await _unitOfWork.OverlayLayouts.AddAsync(layout);
            await _unitOfWork.SaveChangesAsync();
            return Ok(layout);
        }

        /// <summary>Saves the full widget list for a layout (replaces all widgets).</summary>
        [HttpPut("layouts/{id:guid}/widgets")]
        public async Task<IActionResult> SaveWidgets(Guid id, [FromBody] List<SaveWidgetRequest> widgets)
        {
            var layout = await _unitOfWork.OverlayLayouts.GetByIdWithWidgetsAsync(id);
            if (layout == null) return NotFound();

            var existing = await _unitOfWork.OverlayWidgets.GetByLayoutIdAsync(id);
            var existingById = existing.ToDictionary(widget => widget.Id);
            var requestedIds = widgets
                .Where(widget => widget.WidgetId.HasValue && widget.WidgetId.Value != Guid.Empty)
                .Select(widget => widget.WidgetId!.Value)
                .ToList();
            if (requestedIds.Count != requestedIds.Distinct().Count() ||
                requestedIds.Any(widgetId => !existingById.ContainsKey(widgetId)))
            {
                return BadRequest("Widget IDs must be unique and belong to this layout.");
            }

            var retainedIds = requestedIds.ToHashSet();
            foreach (var removedWidget in existing.Where(widget => !retainedIds.Contains(widget.Id)))
                _unitOfWork.OverlayWidgets.Remove(removedWidget);

            foreach (var w in widgets)
            {
                OverlayWidget widget;
                if (w.WidgetId is { } widgetId && widgetId != Guid.Empty)
                {
                    widget = existingById[widgetId];
                }
                else
                {
                    widget = new OverlayWidget { Id = Guid.CreateVersion7(), OverlayLayoutId = id };
                    _unitOfWork.OverlayWidgets.Add(widget);
                }

                widget.WidgetType = w.WidgetType;
                widget.IsEnabled = w.IsEnabled;
                widget.X = w.X;
                widget.Y = w.Y;
                widget.Width = w.Width;
                widget.Height = w.Height;
                widget.ZIndex = w.ZIndex;
                widget.CustomSettings = w.CustomSettings;
            }

            await _unitOfWork.SaveChangesAsync();
            return Ok();
        }

        /// <summary>Sets a layout as the default.</summary>
        [HttpPost("layouts/{id:guid}/set-default")]
        public async Task<IActionResult> SetDefault(Guid id)
        {
            var all = await _unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync();
            foreach (var l in all)
            {
                l.IsDefault = l.Id == id;
                _unitOfWork.OverlayLayouts.Update(l);
            }
            await _unitOfWork.SaveChangesAsync();
            return Ok();
        }

        /// <summary>Deletes a layout and all its widgets (cascade).</summary>
        [HttpDelete("layouts/{id:guid}")]
        public async Task<IActionResult> DeleteLayout(Guid id)
        {
            var layout = await _unitOfWork.OverlayLayouts.GetByIdWithWidgetsAsync(id);
            if (layout == null) return NotFound();
            _unitOfWork.OverlayLayouts.Remove(layout);
            await _unitOfWork.SaveChangesAsync();
            return Ok();
        }

        /// <summary>Returns all widget types known to the registry.</summary>
        [HttpGet("widget-types")]
        public IActionResult GetWidgetTypes()
        {
            return Ok(WidgetRegistry.All.Select(w => new
            {
                w.Type,
                w.DisplayName,
                w.SourcePath,
                w.DefaultWidth,
                w.DefaultHeight
            }));
        }

        /// <summary>
        /// Returns the current on-stream timer state so the timer overlay can synchronise on load.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("timer-state")]
        public IActionResult GetTimerState([FromQuery] string? name = null)
        {
            return Ok(_streamTimerService.GetState(name));
        }

        /// <summary>
        /// Returns all on-stream timers and their current states.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("timers")]
        public IActionResult GetTimers()
        {
            return Ok(_streamTimerService.GetAllStates());
        }

        [AllowAnonymous]
        [HttpGet("fishing-goal")]
        public async Task<IActionResult> GetFishingGoal([FromServices] IFishingChannelGoalService channelGoal) =>
            Ok(await channelGoal.GetStatusAsync());

        [AllowAnonymous]
        [HttpGet("game-night")]
        public async Task<IActionResult> GetGameNight([FromServices] Bot.Commands.Games.Records.IGameNightService gameNights)
        {
            var night = await gameNights.GetCurrentAsync();
            return Ok(new
            {
                active = night != null,
                name = night?.Name,
                rounds = night?.Rounds ?? 0,
                standings = (night?.Standings ?? []).Take(10).Select(x => new { x.Place, x.Name, x.Points })
            });
        }

        /// <summary>
        /// Returns current active fishing tournaments and their standings for overlay widgets.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("fishing-tournaments-standings")]
        public async Task<IActionResult> GetFishingTournamentStandings([FromQuery] int top = 5)
        {
            var safeTop = Math.Clamp(top, 1, 20);

            var tournaments = await _fishingService.GetCurrentFishingTournaments();
            var activeTournaments = tournaments
                .Where(t => t.Status == Database.Bot.Models.Fishing.FishingTournamentStatus.Active)
                .ToList();

            var response = new List<FishingTournamentOverlayResponse>(activeTournaments.Count);
            foreach (var tournament in activeTournaments)
            {
                var standings = await _fishingService.GetFishingTournamentStandings(tournament.Id, safeTop);
                var eligibleSummary = tournament.EligibleCategories.Count > 0
                    ? string.Join(", ", tournament.EligibleCategories.Select(c => c.Category))
                    : (tournament.EligibleFish.Count > 0 ? $"{tournament.EligibleFish.Count} specific fish" : "All Fish");

                response.Add(new FishingTournamentOverlayResponse(
                    tournament.Id,
                    tournament.Name,
                    Helpers.FishingFormatHelper.FormatScoreCategory(tournament.PrimaryScoreCategory),
                    tournament.EndsAtUtc,
                    tournament.RunDurationMinutes,
                    eligibleSummary,
                    standings.Select(s => new FishingTournamentStandingOverlayResponse(
                        s.Rank,
                        s.DisplayName,
                        s.Score,
                        s.CatchCount)).ToList()));
            }

            return Ok(response);
        }

        /// <summary>
        /// Two-way overlay ack called by fishing.js at the exact moment a fish splashes onto screen,
        /// allowing Fishing actions to award points and fire catch triggers in sync with the first
        /// authenticated overlay that displays the catch.
        /// </summary>
        [AllowAnonymous]
        [HttpPost("fishing-revealed")]
        public async Task<IActionResult> NotifyFishingRevealed(
            [FromBody] FishingRevealAckRequest? request,
            [FromServices] IFishingOverlayAckService ackService,
            [FromServices] IOverlaySecurityService overlaySecurityService)
        {
            if (!await overlaySecurityService.ValidateKeyAsync(request?.OverlayKey))
            {
                return Unauthorized();
            }

            if (request == null || request.RevealId == Guid.Empty)
            {
                return BadRequest();
            }

            return ackService.NotifyRevealed(request.RevealId) ? Accepted() : Conflict();
        }

        /// <summary>
        /// Heartbeat/registration endpoint called by fishing.js when loaded with the valid secure overlay key,
        /// allowing FishingHandler to know an authenticated overlay is live and defer points/triggers until reveal.
        /// </summary>
        [AllowAnonymous]
        [HttpPost("fishing-register")]
        public async Task<IActionResult> RegisterFishingOverlay(
            [FromBody] FishingOverlayRegisterRequest? request,
            [FromServices] IFishingOverlayAckService ackService,
            [FromServices] IOverlaySecurityService overlaySecurityService)
        {
            if (!await overlaySecurityService.ValidateKeyAsync(request?.OverlayKey))
            {
                return Unauthorized();
            }

            ackService.RecordRegisteredOverlay();
            return Ok(new { registered = true });
        }

        /// <summary>
        /// Returns active Fishing Frenzy / Hotspot status for the fishing overlay on initial page load.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("fishing-frenzy-state")]
        public IActionResult GetFishingFrenzyState([FromServices] IFishingFrenzyService frenzyService)
        {
            var active = frenzyService.GetActiveFrenzy();
            if (active == null)
            {
                return Ok(new { active = false });
            }

            return Ok(new
            {
                active = true,
                name = active.Name,
                bonusSummary = FishingFrenzyService.BuildBonusSummary(active),
                startedAtUtc = active.StartedAtUtc,
                endsAtUtc = active.EndsAtUtc
            });
        }

        /// <summary>
        /// Returns configurable overlay banner and reminder visibility settings for Fishing overlays.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("fishing-overlay-config")]
        public async Task<IActionResult> GetFishingOverlayConfig(
            [FromServices] IFishingOverlayDisplaySettingsService displaySettingsService)
        {
            var config = await displaySettingsService.GetAsync();
            return Ok(config);
        }

        /// <summary>
        /// Returns current generic counters for overlay widgets.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("counter-state")]
        public async Task<IActionResult> GetCounterState([FromQuery] string? names = null)
        {
            var counters = await _counterService.GetAllCountersAsync();
            if (!string.IsNullOrWhiteSpace(names))
            {
                var requestedNames = names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                counters = counters.Where(c => requestedNames.Contains(c.CounterName, StringComparer.OrdinalIgnoreCase)).ToList();
            }

            return Ok(counters.Select(c => new
            {
                name = c.CounterName,
                displayName = c.DisplayName ?? c.CounterName,
                amount = c.Amount,
                step = c.Step,
                min = c.Min,
                max = c.Max
            }));
        }

        /// <summary>
        /// Returns current death counter for the active game for overlay widgets.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("death-counter-state")]
        public async Task<IActionResult> GetDeathCounterState()
        {
            var (game, count) = await _deathCounterService.GetCurrentDeathCountAsync();
            return Ok(new
            {
                game,
                count
            });
        }

        /// <summary>
        /// Appends CustomSettings JSON fields as URL query parameters onto basePath.
        /// Null/empty/whitespace values are skipped.
        /// </summary>
        private static string BuildSourcePath(string basePath, string? customSettings)
        {
            if (string.IsNullOrWhiteSpace(customSettings)) return basePath;
            try
            {
                using var doc = JsonDocument.Parse(customSettings);
                var parts = doc.RootElement.EnumerateObject()
                    .Where(p => p.Value.ValueKind != JsonValueKind.Null
                             && p.Value.ValueKind != JsonValueKind.Undefined)
                    .Select(p =>
                    {
                        var val = p.Value.ValueKind == JsonValueKind.String
                            ? p.Value.GetString() ?? ""
                            : p.Value.GetRawText();
                        return (key: p.Name, val);
                    })
                    .Where(t => !string.IsNullOrWhiteSpace(t.val))
                    .Select(t => $"{Uri.EscapeDataString(t.key)}={Uri.EscapeDataString(t.val)}")
                    .ToList();

                return parts.Count > 0 ? basePath + "?" + string.Join("&", parts) : basePath;
            }
            catch
            {
                return basePath;
            }
        }
    }

    public record OverlayConfigResponse(string Name, int CanvasWidth, int CanvasHeight, List<OverlayWidgetResponse> Widgets);
    public record OverlayWidgetResponse(Guid WidgetId, string WidgetType, string SourcePath, bool IsEnabled, int X, int Y, int Width, int Height, int ZIndex);
    public record OverlayLayoutSummary(Guid Id, string Name, bool IsDefault);
    public record CreateLayoutRequest(string Name, bool IsDefault);
    public record SaveWidgetRequest(string WidgetType, bool IsEnabled, int X, int Y, int Width, int Height, int ZIndex, string? CustomSettings, Guid? WidgetId = null);
    public record FishingTournamentOverlayResponse(Guid Id, string Name, string ScoreCategory, DateTime? EndsAtUtc, int RunDurationMinutes, string EligibleSummary, List<FishingTournamentStandingOverlayResponse> Standings);
    public record FishingTournamentStandingOverlayResponse(int Rank, string Username, double Score, int CatchCount);
    public record FishingRevealAckRequest(Guid RevealId, string? OverlayKey = null);
    public record FishingOverlayRegisterRequest(string? OverlayKey);
}
