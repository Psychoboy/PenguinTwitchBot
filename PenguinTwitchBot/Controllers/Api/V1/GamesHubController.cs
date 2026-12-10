using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Games.Common;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Pages.Games;
using PenguinTwitchBot.Pages.PointGameSettings;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record GamePacingDto(
    string PacingMode,
    int GlobalMinigameGapSeconds,
    bool SuppressCooldownChatMessages,
    bool SuppressAutomatedPointAddChatMessages,
    int RemainingGapSeconds);

public sealed record UpdateGamePacingRequest(
    string PacingMode,
    int GlobalMinigameGapSeconds,
    bool SuppressCooldownChatMessages,
    bool SuppressAutomatedPointAddChatMessages);

public sealed record GameHubItemDto(
    string Id,
    string Title,
    string Kind,
    string Route,
    string DefaultCommandName,
    string CommandLabel,
    string FeatureKey,
    bool Enabled,
    bool HasFeature,
    string Description,
    string? HelpTopic,
    bool HasOutcomeAutomations);

public sealed record GamesHubResponseDto(
    GamePacingDto Pacing,
    bool DropGamesEnabled,
    IReadOnlyList<GameHubItemDto> Games);

public sealed record SetGameFeatureRequest(bool Enabled);

public sealed record RaffleDefaultItemDto(
    IReadOnlyList<string> RaffleNames,
    string PointGameName,
    bool HasExplicitPointTypeOverride,
    bool IsDynamic,
    bool IsOwnedByOtherSettingsSurface,
    Guid? PointTypeId);

public sealed record RafflePointTypeOptionDto(Guid Id, string Name);

public sealed record RaffleDefaultsResponseDto(
    IReadOnlyList<RafflePointTypeOptionDto> PointTypes,
    IReadOnlyList<RaffleDefaultItemDto> Entries);

public sealed record SaveRaffleDefaultRequest(Guid PointTypeId);

public sealed record ChatGameCommandDto(
    Guid Id,
    string CommandName,
    string CustomCommandName,
    string Cooldowns,
    bool Disabled,
    bool DisabledByFeature);

public sealed record ChatGameSettingFieldDto(
    string Key,
    string Label,
    string FieldType,
    string? HelperText,
    double? Min,
    double? Max,
    bool Required);

public sealed record ChatGameSettingSectionDto(
    string Title,
    string? Description,
    int Columns,
    IReadOnlyList<ChatGameSettingFieldDto> Fields);

public sealed record ChatGameExtraActionDto(
    int Index,
    string Label,
    string Color);

public sealed record ChatGameSettingsResponseDto(
    string Id,
    string Title,
    string Description,
    string DefaultCommandName,
    string FeatureKey,
    bool Enabled,
    bool HasFeature,
    string? HelpTopic,
    bool HasOutcomeAutomations,
    IReadOnlyList<ChatGameCommandDto> Commands,
    string? PointsGameName,
    IReadOnlyList<RafflePointTypeOptionDto> PointTypes,
    Guid? SelectedPointTypeId,
    IReadOnlyList<ChatGameSettingSectionDto> Sections,
    Dictionary<string, object?> Values,
    IReadOnlyList<ChatGameExtraActionDto> ExtraActions);

public sealed record SaveChatGameSettingsRequest(
    Dictionary<string, JsonElement> Values,
    Guid? PointTypeId);

[ApiController]
[Route("api/v1/admin/games")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class GamesHubController(
    IFeatureRuntimeCoordinator featureRuntimeCoordinator,
    IChatNoiseSettingsService chatNoiseSettings,
    IGamePacingService gamePacingService,
    IActionManagementService actionManagementService,
    ICommandHandler commandHandler,
    IPointsSystem pointsSystem,
    IServiceProvider serviceProvider) : ControllerBase
{
    [HttpGet("hub")]
    [ProducesResponseType(typeof(GamesHubResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GamesHubResponseDto>> GetHub()
    {
        var pacing = await BuildPacingDtoAsync();
        var games = GameDescriptorRegistry.All
            .Select(g => new GameHubItemDto(
                g.Id,
                g.Title,
                g.Kind.ToString(),
                g.Route,
                g.DefaultCommandName,
                g.CommandLabel,
                g.FeatureKey,
                featureRuntimeCoordinator.IsEnabled(g.FeatureKey),
                featureRuntimeCoordinator.HasFeature(g.FeatureKey),
                g.Description,
                g.HelpTopic,
                g.GetOutcomeEvents(g.DefaultCommandName).Count > 0))
            .ToList();

        return Ok(new GamesHubResponseDto(
            pacing,
            featureRuntimeCoordinator.IsEnabled(FeatureKeys.DropGames),
            games));
    }

    [HttpPut("pacing")]
    [ProducesResponseType(typeof(GamePacingDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GamePacingDto>> UpdatePacing([FromBody] UpdateGamePacingRequest request)
    {
        if (!Enum.TryParse<StreamChatPacingMode>(request.PacingMode, true, out var mode))
        {
            return Problem(title: "Invalid pacing mode", detail: $"Unknown pacing mode '{request.PacingMode}'.", statusCode: StatusCodes.Status400BadRequest);
        }

        var gap = Math.Clamp(request.GlobalMinigameGapSeconds, 0, 7200);
        await chatNoiseSettings.SetPacingModeAsync(mode);
        if (mode == StreamChatPacingMode.Blitz)
        {
            gamePacingService.ResetCooldown();
        }
        await chatNoiseSettings.SetGlobalMinigameGapSecondsAsync(gap);
        await chatNoiseSettings.SetSuppressCooldownChatMessagesAsync(request.SuppressCooldownChatMessages);
        await chatNoiseSettings.SetSuppressAutomatedPointAddChatMessagesAsync(request.SuppressAutomatedPointAddChatMessages);

        return Ok(await BuildPacingDtoAsync());
    }

    [HttpPost("pacing/reset-gap")]
    [ProducesResponseType(typeof(GamePacingDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<GamePacingDto>> ResetGap()
    {
        gamePacingService.ResetCooldown();
        return Ok(await BuildPacingDtoAsync());
    }

    [HttpPut("feature/{featureKey}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetFeatureEnabled(string featureKey, [FromBody] SetGameFeatureRequest request)
    {
        if (string.IsNullOrWhiteSpace(featureKey) || !featureRuntimeCoordinator.HasFeature(featureKey))
        {
            return Problem(title: "Unknown feature", detail: $"Feature '{featureKey}' is not registered.", statusCode: StatusCodes.Status404NotFound);
        }

        await featureRuntimeCoordinator.SetEnabledAsync(featureKey, request.Enabled);
        return NoContent();
    }

    [HttpGet("raffles")]
    [ProducesResponseType(typeof(RaffleDefaultsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RaffleDefaultsResponseDto>> GetRaffleDefaults()
    {
        var actionsTask = actionManagementService.GetAllActionsAsync();
        var mappingsTask = pointsSystem.GetPointTypesForGames();
        var pointTypesTask = pointsSystem.GetPointTypes();
        await Task.WhenAll(actionsTask, mappingsTask, pointTypesTask);

        var mappings = mappingsTask.Result;
        var pointTypes = pointTypesTask.Result
            .Select(pt => new RafflePointTypeOptionDto(pt.Id, pt.Name))
            .ToList();
        var defaultPointTypeId = pointTypes.FirstOrDefault()?.Id;

        var entries = RafflePointGameDefaults.Discover(actionsTask.Result)
            .Select(def => new RaffleDefaultItemDto(
                def.RaffleNames,
                def.PointGameName,
                def.HasExplicitPointTypeOverride,
                def.IsDynamic,
                def.IsOwnedByOtherSettingsSurface,
                mappings.FirstOrDefault(m => string.Equals(m.Setting.GameName, def.PointGameName, StringComparison.OrdinalIgnoreCase))?.PointType.Id ?? defaultPointTypeId))
            .ToList();

        return Ok(new RaffleDefaultsResponseDto(pointTypes, entries));
    }

    [HttpPut("raffles/{pointGameName}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveRaffleDefault(string pointGameName, [FromBody] SaveRaffleDefaultRequest request)
    {
        if (string.IsNullOrWhiteSpace(pointGameName) || request.PointTypeId == Guid.Empty)
        {
            return Problem(title: "Invalid request", detail: "Point game name and point type are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var actions = await actionManagementService.GetAllActionsAsync();
        var match = RafflePointGameDefaults.Discover(actions)
            .FirstOrDefault(d => string.Equals(d.PointGameName, pointGameName, StringComparison.OrdinalIgnoreCase));
        if (match == null)
        {
            return Problem(title: "Not found", detail: $"Raffle point game '{pointGameName}' was not found.", statusCode: StatusCodes.Status404NotFound);
        }
        if (match.IsDynamic || match.IsOwnedByOtherSettingsSurface)
        {
            return Problem(title: "Not editable here", detail: "This raffle point mapping is managed elsewhere.", statusCode: StatusCodes.Status400BadRequest);
        }

        await pointsSystem.SetPointTypeForGame(match.PointGameName, request.PointTypeId);
        return NoContent();
    }

    [HttpGet("chat/{gameId}")]
    [ProducesResponseType(typeof(ChatGameSettingsResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ChatGameSettingsResponseDto>> GetChatGameSettings(string gameId)
    {
        var game = GameDescriptorRegistry.FindById(gameId);
        if (game == null || game.Kind != GameKind.Chat)
        {
            return Problem(title: "Game not found", detail: $"Chat game '{gameId}' was not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var provider = CreateSettingsProvider(game);
        if (provider == null)
        {
            return Problem(title: "No settings provider", detail: $"No settings provider is registered for '{game.Title}'.", statusCode: StatusCodes.Status404NotFound);
        }

        var allCommands = await commandHandler.GetDefaultCommandsFromDb();
        var commands = allCommands
            .Where(c => game.CommandNames.Contains(c.CommandName, StringComparer.OrdinalIgnoreCase))
            .OrderBy(c => c.CustomCommandName)
            .Select(c => new ChatGameCommandDto(
                c.Id,
                c.CommandName,
                c.CustomCommandName,
                DescribeCooldowns(c),
                c.Disabled,
                c.DisabledByFeature))
            .ToList();

        var values = await provider.LoadAsync(serviceProvider);
        List<RafflePointTypeOptionDto> pointTypes = [];
        Guid? selectedPointTypeId = null;
        if (provider.PointsGameName != null)
        {
            var pts = await pointsSystem.GetPointTypes();
            pointTypes = pts.Select(pt => new RafflePointTypeOptionDto(pt.Id, pt.Name)).ToList();
            selectedPointTypeId = (await pointsSystem.GetPointTypeForGame(provider.PointsGameName))?.Id;
        }

        var sections = provider.GetSections()
            .Select(s => new ChatGameSettingSectionDto(
                s.Title,
                s.Description,
                s.Columns,
                s.Fields.Select(f => new ChatGameSettingFieldDto(
                    f.Key,
                    f.Label,
                    f.FieldType.ToString(),
                    f.HelperText,
                    f.Min is int mi ? mi : f.Min is double md ? md : null,
                    f.Max is int ma ? ma : f.Max is double mda ? mda : null,
                    f.Required)).ToList()))
            .ToList();

        var extraActions = (provider.GetExtraActions() ?? [])
            .Select((a, idx) => new ChatGameExtraActionDto(idx, a.Label, a.Color.ToString()))
            .ToList();

        return Ok(new ChatGameSettingsResponseDto(
            game.Id,
            game.Title,
            game.Description,
            game.DefaultCommandName,
            game.FeatureKey,
            featureRuntimeCoordinator.IsEnabled(game.FeatureKey),
            featureRuntimeCoordinator.HasFeature(game.FeatureKey),
            game.HelpTopic,
            game.GetOutcomeEvents(game.DefaultCommandName).Count > 0,
            commands,
            provider.PointsGameName,
            pointTypes,
            selectedPointTypeId,
            sections,
            values,
            extraActions));
    }

    [HttpPut("chat/{gameId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveChatGameSettings(string gameId, [FromBody] SaveChatGameSettingsRequest request)
    {
        var game = GameDescriptorRegistry.FindById(gameId);
        if (game == null || game.Kind != GameKind.Chat)
        {
            return Problem(title: "Game not found", detail: $"Chat game '{gameId}' was not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var provider = CreateSettingsProvider(game);
        if (provider == null)
        {
            return Problem(title: "No settings provider", detail: $"No settings provider is registered for '{game.Title}'.", statusCode: StatusCodes.Status404NotFound);
        }

        var coerced = CoerceProviderValues(provider, request.Values);
        var validationError = ValidateProviderRanges(provider, coerced) ?? provider.Validate(coerced);
        if (!string.IsNullOrWhiteSpace(validationError))
        {
            return Problem(title: "Validation failed", detail: validationError, statusCode: StatusCodes.Status400BadRequest);
        }

        await provider.SaveAsync(serviceProvider, coerced);
        if (provider.PointsGameName != null && request.PointTypeId is { } pointTypeId && pointTypeId != Guid.Empty)
        {
            await pointsSystem.SetPointTypeForGame(provider.PointsGameName, pointTypeId);
        }

        return NoContent();
    }

    [HttpPost("chat/{gameId}/actions/{index:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RunChatGameExtraAction(string gameId, int index)
    {
        var game = GameDescriptorRegistry.FindById(gameId);
        if (game == null || game.Kind != GameKind.Chat)
        {
            return Problem(title: "Game not found", detail: $"Chat game '{gameId}' was not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var provider = CreateSettingsProvider(game);
        var actions = provider?.GetExtraActions();
        if (actions == null || index < 0 || index >= actions.Count)
        {
            return Problem(title: "Action not found", detail: "The requested game action does not exist.", statusCode: StatusCodes.Status404NotFound);
        }

        await actions[index].Handler(serviceProvider);
        return NoContent();
    }

    private async Task<GamePacingDto> BuildPacingDtoAsync()
    {
        var snapshot = await chatNoiseSettings.GetSnapshotAsync();
        var status = await gamePacingService.GetStatusAsync();
        return new GamePacingDto(
            snapshot.PacingMode.ToString(),
            snapshot.GlobalMinigameGapSeconds,
            snapshot.SuppressCooldownChatMessages,
            snapshot.SuppressAutomatedPointAddChatMessages,
            status.RemainingGapSeconds);
    }

    private static IGameSettingsFormProvider? CreateSettingsProvider(GameDescriptor? game) =>
        game?.Kind == GameKind.Chat && game.SettingsProviderType != null &&
        typeof(IGameSettingsFormProvider).IsAssignableFrom(game.SettingsProviderType)
            ? Activator.CreateInstance(game.SettingsProviderType) as IGameSettingsFormProvider
            : null;

    internal static Dictionary<string, object?> CoerceProviderValues(
        IGameSettingsFormProvider provider,
        Dictionary<string, JsonElement>? raw)
    {
        var fieldTypes = provider.GetSections()
            .SelectMany(s => s.Fields)
            .ToDictionary(f => f.Key, f => f.FieldType, StringComparer.OrdinalIgnoreCase);

        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (raw == null) return result;

        foreach (var (key, elem) in raw)
        {
            if (!fieldTypes.TryGetValue(key, out var fieldType))
                continue;

            result[key] = fieldType switch
            {
                GameSettingFieldType.Int => elem.ValueKind switch
                {
                    JsonValueKind.Number when elem.TryGetInt32(out var i) => i,
                    JsonValueKind.Number => (int)Math.Round(elem.GetDouble()),
                    JsonValueKind.String when int.TryParse(elem.GetString(), out var i) => i,
                    _ => 0
                },
                GameSettingFieldType.Double => elem.ValueKind switch
                {
                    JsonValueKind.Number => elem.GetDouble(),
                    JsonValueKind.String when double.TryParse(elem.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) => d,
                    _ => 0.0
                },
                GameSettingFieldType.Bool => elem.ValueKind switch
                {
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.String when bool.TryParse(elem.GetString(), out var b) => b,
                    _ => false
                },
                _ => elem.ValueKind == JsonValueKind.Null ? "" : elem.ToString()
            };
        }

        // Ensure all declared fields exist in the dictionary with safe defaults
        foreach (var (key, fieldType) in fieldTypes)
        {
            if (result.ContainsKey(key)) continue;
            result[key] = fieldType switch
            {
                GameSettingFieldType.Int => 0,
                GameSettingFieldType.Double => 0.0,
                GameSettingFieldType.Bool => false,
                _ => ""
            };
        }

        return result;
    }

    internal static string? ValidateProviderRanges(
        IGameSettingsFormProvider provider,
        IReadOnlyDictionary<string, object?> values)
    {
        foreach (var field in provider.GetSections().SelectMany(s => s.Fields))
        {
            if (!values.TryGetValue(field.Key, out var raw)) continue;
            double? value = raw switch { int i => i, double d => d, _ => null };
            if (value is not { } v) continue;
            if (ToDouble(field.Min) is { } min && v < min)
                return $"{field.Label} must be at least {field.Min}.";
            if (ToDouble(field.Max) is { } max && v > max)
                return $"{field.Label} must be at most {field.Max}.";
        }
        return null;
    }

    private static double? ToDouble(object? bound) => bound switch
    {
        int i => i,
        double d => d,
        _ => null
    };

    private static string DescribeCooldowns(PenguinTwitchBot.Database.Bot.Models.Commands.DefaultCommand command)
    {
        var cooldowns = new List<string>();
        if (command.UserCooldown > 0)
            cooldowns.Add($"User {command.UserCooldown}{(command.UserCooldownMax > command.UserCooldown ? $"-{command.UserCooldownMax}" : string.Empty)}s");
        if (command.GlobalCooldown > 0)
            cooldowns.Add($"Global {command.GlobalCooldown}{(command.GlobalCooldownMax > command.GlobalCooldown ? $"-{command.GlobalCooldownMax}" : string.Empty)}s");
        return cooldowns.Count == 0 ? "None" : string.Join(" / ", cooldowns);
    }
}
