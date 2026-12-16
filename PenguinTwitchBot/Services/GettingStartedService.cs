using System.Net.WebSockets;
using System.Text.Json;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Overlay;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Services;

public sealed record GettingStartedStatus(
    bool StreamerConnected,
    bool BotTested,
    bool BotIsModerator,
    bool HasAction,
    bool OverlayConnected,
    bool HasIntegration,
    string? OverlayLayoutName,
    bool Completed,
    bool Dismissed);

public interface IGettingStartedService
{
    Task<GettingStartedStatus> GetStatusAsync();
    Task SetDismissedAsync(bool dismissed);
    Task RecordBotTestAsync();
    Task<string> EnsureStarterOverlayAsync();
}

public sealed class GettingStartedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ITwitchService twitchService,
    IWebSocketMessenger webSocketMessenger,
    ILogger<GettingStartedService> logger,
    TimeProvider? timeProvider = null) : IGettingStartedService
{
    public const string SettingName = "GettingStarted.State";
    public const string StarterOverlayName = "Main overlay";
    private static readonly TimeSpan ModeratorCheckInterval = TimeSpan.FromSeconds(15);
    private static readonly string[] IntegrationKeys = ["youtubeApi", "Discord:discordToken", "Weather:ApiKey", "OpenAI:ApiKey"];

    private sealed record SavedState
    {
        public string? TestedBotUserId { get; init; }
        public string? ModeratorBotUserId { get; init; }
        public bool OverlaySeen { get; init; }
        public bool Completed { get; init; }
        public bool Dismissed { get; init; }
    }

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private DateTimeOffset _lastModeratorCheck = DateTimeOffset.MinValue;

    public async Task<GettingStartedStatus> GetStatusAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var saved = await LoadAsync(unitOfWork);
            var state = saved;

            var streamerConnected = twitchService.IsServiceUp();
            var botUserId = await GetBotUserIdAsync();
            if (botUserId != null && state.ModeratorBotUserId != botUserId && await IsModeratorAsync(botUserId))
                state = state with { ModeratorBotUserId = botUserId };
            if (!state.OverlaySeen && await IsOverlayConnectedAsync())
                state = state with { OverlaySeen = true };

            var hasAction = (await scope.ServiceProvider.GetRequiredService<IActionManagementService>().GetActionSummariesAsync()).Count > 0;
            var botTested = botUserId != null && state.TestedBotUserId == botUserId;
            var botIsModerator = botUserId != null && state.ModeratorBotUserId == botUserId;
            if (streamerConnected && botTested && botIsModerator && hasAction && state.OverlaySeen)
                state = state with { Completed = true };
            if (state != saved)
                await SaveAsync(unitOfWork, state);

            var layouts = await unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync();
            return new GettingStartedStatus(
                streamerConnected,
                botTested,
                botIsModerator,
                hasAction,
                state.OverlaySeen,
                IntegrationKeys.Any(key => !string.IsNullOrWhiteSpace(configuration[key])),
                (layouts.FirstOrDefault(layout => layout.IsDefault) ?? layouts.FirstOrDefault())?.Name,
                state.Completed,
                state.Dismissed);
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task SetDismissedAsync(bool dismissed) => UpdateAsync(state => state with { Dismissed = dismissed });

    public async Task RecordBotTestAsync()
    {
        if (await GetBotUserIdAsync() is { } botUserId)
            await UpdateAsync(state => state with { TestedBotUserId = botUserId });
    }

    public async Task<string> EnsureStarterOverlayAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var layouts = await unitOfWork.OverlayLayouts.GetAllWithWidgetsAsync();
            if ((layouts.FirstOrDefault(layout => layout.IsDefault) ?? layouts.FirstOrDefault()) is { } existing)
                return existing.Name;

            await unitOfWork.OverlayLayouts.AddAsync(new OverlayLayout
            {
                Name = StarterOverlayName,
                IsDefault = true,
                Widgets = [FullSizeWidget("alerts", 1), FullSizeWidget("fireworks", 2)]
            });
            await unitOfWork.SaveChangesAsync();
            return StarterOverlayName;
        }
        finally
        {
            _lock.Release();
        }
    }

    private static OverlayWidget FullSizeWidget(string type, int zIndex) => new()
    {
        Id = Guid.CreateVersion7(),
        WidgetType = type,
        IsEnabled = true,
        Width = 1920,
        Height = 1080,
        ZIndex = zIndex
    };

    private async Task<string?> GetBotUserIdAsync()
    {
        try
        {
            return await twitchService.GetBotUserId();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not look up the bot account");
            return null;
        }
    }

    private async Task<bool> IsModeratorAsync(string botUserId)
    {
        var now = _time.GetUtcNow();
        if (now - _lastModeratorCheck < ModeratorCheckInterval) return false;
        _lastModeratorCheck = now;
        try
        {
            return await twitchService.GetBroadcasterUserId() == botUserId ||
                   (await twitchService.GetModerators())?.Any(moderator => moderator.UserId == botUserId) == true;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not check whether the bot is a moderator");
            return false;
        }
    }

    private async Task<bool> IsOverlayConnectedAsync() =>
        (await webSocketMessenger.GetStatusAsync()).Connections.Any(connection => connection.State == WebSocketState.Open);

    private async Task UpdateAsync(Func<SavedState, SavedState> change)
    {
        await _lock.WaitAsync();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await SaveAsync(unitOfWork, change(await LoadAsync(unitOfWork)));
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<SavedState> LoadAsync(IUnitOfWork unitOfWork)
    {
        var setting = (await unitOfWork.Settings.GetAsync(setting => setting.Name == SettingName)).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(setting?.StringSetting)) return new SavedState();
        try
        {
            return JsonSerializer.Deserialize<SavedState>(setting.StringSetting) ?? new SavedState();
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Could not read the Getting Started state; starting over");
            return new SavedState();
        }
    }

    private static async Task SaveAsync(IUnitOfWork unitOfWork, SavedState state)
    {
        var json = JsonSerializer.Serialize(state);
        var setting = (await unitOfWork.Settings.GetAsync(setting => setting.Name == SettingName)).FirstOrDefault();
        if (setting is null)
        {
            await unitOfWork.Settings.AddAsync(new Setting { Name = SettingName, DataType = Setting.DataTypeEnum.String, StringSetting = json });
        }
        else
        {
            setting.StringSetting = json;
            unitOfWork.Settings.Update(setting);
        }
        await unitOfWork.SaveChangesAsync();
    }
}
