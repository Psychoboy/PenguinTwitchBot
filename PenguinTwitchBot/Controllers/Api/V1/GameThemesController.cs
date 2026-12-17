using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Features;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/games/themes")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class GameThemesController(
    IDropGamesSettingsService settingsService,
    IFeatureRuntimeCoordinator featureRuntimeCoordinator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GameThemesResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GameThemesResponseDto>> GetThemes()
    {
        var settings = await settingsService.GetSettingsAsync();
        return Ok(new GameThemesResponseDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            settings.Themes,
            BuildSoundFallbacks(settings)));
    }

    [HttpPut]
    [ProducesResponseType(typeof(GameThemesResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GameThemesResponseDto>> SaveThemes([FromBody] SaveGameThemesRequest request)
    {
        if (request.Themes == null || request.Themes.Count == 0)
        {
            return Problem(title: "Invalid themes", detail: "At least one theme is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.Themes.Any(t => t is null))
        {
            return Problem(title: "Invalid themes", detail: "Theme entries cannot be null.", statusCode: StatusCodes.Status400BadRequest);
        }

        var settings = await settingsService.GetSettingsAsync();
        settings.Themes = request.Themes;

        var validIds = new HashSet<string>(settings.Themes.Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
        if (!validIds.Contains(settings.Balloon.ActiveThemeId)) settings.Balloon.ActiveThemeId = "spring";
        if (!validIds.Contains(settings.Curling.ActiveThemeId)) settings.Curling.ActiveThemeId = "spring";
        if (!validIds.Contains(settings.Golf.ActiveThemeId)) settings.Golf.ActiveThemeId = "spring";
        if (!validIds.Contains(settings.Racing.ActiveThemeId)) settings.Racing.ActiveThemeId = "spring";
        if (!validIds.Contains(settings.Platform.ActiveThemeId)) settings.Platform.ActiveThemeId = "spring";
        if (!validIds.Contains(settings.Parachute.ActiveThemeId)) settings.Parachute.ActiveThemeId = "spring";
        if (!validIds.Contains(settings.Plinko.ActiveThemeId)) settings.Plinko.ActiveThemeId = "spring";

        await settingsService.SaveSettingsAsync(settings);
        return Ok(new GameThemesResponseDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            settings.Themes,
            BuildSoundFallbacks(settings)));
    }

    [HttpPost("restore-stock")]
    [ProducesResponseType(typeof(GameThemesResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GameThemesResponseDto>> RestoreStockThemes()
    {
        var settings = await settingsService.GetSettingsAsync();
        var defaults = DropGameTheme.CreateDefaultSeasonalThemes();
        foreach (var def in defaults)
        {
            var idx = settings.Themes.FindIndex(t => t.Id.Equals(def.Id, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
                settings.Themes[idx] = def;
            else
                settings.Themes.Insert(0, def);
        }

        await settingsService.SaveSettingsAsync(settings);
        return Ok(new GameThemesResponseDto(
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            settings.Themes,
            BuildSoundFallbacks(settings)));
    }

    private static Dictionary<string, string> BuildSoundFallbacks(DropGamesSettings s) => new()
    {
        ["balloonStartSound"] = FormatFallback(s.Balloon.StartSound),
        ["balloonEndSound"] = FormatFallback(s.Balloon.EndSound),
        ["balloonLaunchSound"] = FormatFallback(s.Balloon.LaunchSound),
        ["balloonPopSound"] = FormatFallback(s.Balloon.PopSound),
        ["balloonBonkSound"] = FormatFallback(s.Balloon.BonkSound),
        ["balloonNudgeSound"] = FormatFallback(s.Balloon.NudgeSound),
        ["balloonWinSound"] = FormatFallback(s.Balloon.WinSound),

        ["curlingStartSound"] = FormatFallback(s.Curling.StartSound),
        ["curlingEndSound"] = FormatFallback(s.Curling.EndSound),
        ["curlingSlideSound"] = FormatFallback(s.Curling.SlideSound),
        ["curlingSweepSound"] = FormatFallback(s.Curling.SweepSound),
        ["curlingHitSound"] = FormatFallback(s.Curling.HitSound),
        ["curlingScoreSound"] = FormatFallback(s.Curling.ScoreSound),
        ["curlingWinSound"] = FormatFallback(s.Curling.WinSound),
        ["curlingFoulSound"] = FormatFallback(s.Curling.FoulSound),

        ["golfStartSound"] = FormatFallback(s.Golf.StartSound),
        ["golfEndSound"] = FormatFallback(s.Golf.EndSound),
        ["golfStrikeSound"] = FormatFallback(s.Golf.StrikeSound),
        ["golfBounceSound"] = FormatFallback(s.Golf.BounceSound),
        ["golfCupSound"] = FormatFallback(s.Golf.CupSound),
        ["golfLipOutSound"] = FormatFallback(s.Golf.LipOutSound),
        ["golfWinSound"] = FormatFallback(s.Golf.WinSound),

        ["racingStartSound"] = FormatFallback(s.Racing.StartSound),
        ["racingEndSound"] = FormatFallback(s.Racing.EndSound),
        ["racingEngineSound"] = FormatFallback(s.Racing.EngineSound),
        ["racingScreechSound"] = FormatFallback(s.Racing.ScreechSound),
        ["racingCrashSound"] = FormatFallback(s.Racing.CrashSound),
        ["racingBoostSound"] = FormatFallback(s.Racing.BoostSound),
        ["racingWinSound"] = FormatFallback(s.Racing.WinSound),

        ["platformStartSound"] = FormatFallback(s.Platform.StartSound),
        ["platformEndSound"] = FormatFallback(s.Platform.EndSound),
        ["platformLandSound"] = FormatFallback(s.Platform.LandSound),
        ["platformWobbleSound"] = FormatFallback(s.Platform.WobbleSound),
        ["platformFakeOutSound"] = FormatFallback(s.Platform.FakeOutSound),
        ["platformDrumrollSound"] = FormatFallback(s.Platform.DrumrollSound),
        ["platformFallSound"] = FormatFallback(s.Platform.FallSound),
        ["platformWinSound"] = FormatFallback(s.Platform.WinSound),

        ["parachuteStartSound"] = FormatFallback(s.Parachute.StartSound),
        ["parachuteEndSound"] = FormatFallback(s.Parachute.EndSound),
        ["parachuteDropSound"] = FormatFallback(s.Parachute.DropSound),
        ["parachuteFlapSound"] = FormatFallback(s.Parachute.ParachuteFlapSound),
        ["parachuteWinSound"] = FormatFallback(s.Parachute.WinSound),
        ["parachuteRocketLaunchSound"] = FormatFallback(s.Parachute.RocketLaunchSound),
        ["parachuteRocketExplodeSound"] = FormatFallback(s.Parachute.RocketExplodeSound),
        ["parachutePopSound"] = FormatFallback(s.Parachute.ParachutePopSound),
        ["parachuteCannonballSound"] = FormatFallback(s.Parachute.CannonballSound),
        ["parachuteCrashLandSound"] = FormatFallback(s.Parachute.CrashLandSound),

        ["plinkoStartSound"] = FormatFallback(s.Plinko.StartSound),
        ["plinkoEndSound"] = FormatFallback(s.Plinko.EndSound),
        ["plinkoDropSound"] = FormatFallback(s.Plinko.DropSound),
        ["plinkoWinSound"] = FormatFallback(s.Plinko.WinSound),
        ["plinkoPegCollisionSound"] = FormatFallback(s.Plinko.PegCollisionSound),
    };

    private static string FormatFallback(DropGameSoundConfig? config)
    {
        if (config == null || !config.Enabled)
            return "Disabled in overall settings";
        var file = string.IsNullOrWhiteSpace(config.AudioFile) ? "(no file selected)" : config.AudioFile;
        return $"Overall active: {file} at {config.Volume}% volume";
    }
}
