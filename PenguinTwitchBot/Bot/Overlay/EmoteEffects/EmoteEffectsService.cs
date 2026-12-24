using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Alias.Requests;
using PenguinTwitchBot.Bot.Commands.Moderation;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Bot.WebSocketEvents;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Database.Bot.Models.Overlay;

namespace PenguinTwitchBot.Bot.Overlay.EmoteEffects;

public interface IEmoteEffectsService
{
    Task<EmoteEffectsSettings> GetSettingsAsync();
    Task SaveSettingsAsync(EmoteEffectsSettings settings);
    Task<int> SpawnAsync(EmoteSpawnRequest request);
    Task<bool> ClearAsync();
    Task HandleChatAsync(ChatMessageEventArgs message);
    Task<List<EmoteImage>> ResolveEmotesAsync(IEnumerable<string> namesOrUrls);
    string CurrentSeason(EmoteEffectsSettings settings);
    Dictionary<string, object> SettingsPayload(EmoteEffectsSettings settings);
}

public sealed class EmoteEffectsService(
    IServiceBackbone backbone, ICommandHandler commands, Application.Notifications.IPenguinDispatcher dispatcher,
    IEmoteEffectsStore store, IWebSocketMessenger messenger, IEmoteService emoteService, IKnownBots knownBots,
    IDefaultCommandTriggerService triggers, ILogger<EmoteEffectsService> logger, TimeProvider? timeProvider = null)
    : BaseCommandService(backbone, commands, ModuleNameValue, dispatcher), IEmoteEffectsService, IHostedService
{
    public const string ModuleNameValue = "EmoteEffects";
    public const string ComboCommandName = "emoterain";
    public const string ClearCommandName = "emoteclear";
    private const int MaxAgeMs = 5000;

    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _settingsLock = new(1, 1);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _passiveCooldowns = new();
    private readonly Lock _budgetLock = new();
    private EmoteComboTracker? _combos;
    private EmoteEffectsSettings? _settings;
    private double _tokens = -1;
    private DateTimeOffset _lastRefill;
    private volatile bool _active;

    private EmoteComboTracker Combos => _combos ??= new EmoteComboTracker(_clock);

    public override async Task Register()
    {
        foreach (var kind in EmoteEffectKinds.All)
        {
            await RegisterDefaultCommand(EmoteEffectKinds.CommandFor(kind), this, ModuleName, Database.Bot.Models.Rank.Moderator, globalCoolDown: 30,
                description: kind == EmoteEffectKinds.Spell
                    ? "Spell a word out of emotes on the overlay, e.g. !emotetext HYPE Kappa."
                    : $"Show the {EmoteEffectKinds.DisplayNames[kind]} emote effect on the overlay with the emotes in your message.");
        }
        await RegisterDefaultCommand(ClearCommandName, this, ModuleName, Database.Bot.Models.Rank.Moderator,
            description: "Remove every emote from the Emote Effects overlay.");
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _active = true;
        await Register();
        await CurrentAsync();
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _active = false;
        Combos.Reset();
        return Task.CompletedTask;
    }

    public async Task<EmoteEffectsSettings> GetSettingsAsync() => EmoteEffectsStore.Copy(await CurrentAsync());

    /// <summary>The cached settings, shared and never changed in place: saving swaps in a new copy.</summary>
    private async Task<EmoteEffectsSettings> CurrentAsync()
    {
        if (_settings != null) return _settings;
        await _settingsLock.WaitAsync();
        try
        {
            return _settings ??= await store.LoadAsync();
        }
        finally { _settingsLock.Release(); }
    }

    public async Task SaveSettingsAsync(EmoteEffectsSettings settings)
    {
        EmoteEffectsStore.Validate(settings);
        await _settingsLock.WaitAsync();
        try
        {
            await store.SaveAsync(settings);
            _settings = EmoteEffectsStore.Copy(settings);
            _tokens = -1;
        }
        finally { _settingsLock.Release(); }
        if (!settings.Combo.Enabled) Combos.Reset();
        await SendAsync("Settings", SettingsPayload(settings));
    }

    public string CurrentSeason(EmoteEffectsSettings settings) => Resolve(settings.Seasonal).Season;

    private (string Season, string CustomImage) Resolve(EmoteSeasonalSettings seasonal)
    {
        if (seasonal.Mode != EmoteSeasons.Auto) return (seasonal.Mode, seasonal.CustomImage);
        var today = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        var match = EmoteSeasons.OverrideFor(seasonal.DateOverrides, today);
        return match is null ? (EmoteSeasons.ForDate(today), seasonal.CustomImage) : (match.Season, match.CustomImage);
    }

    public Dictionary<string, object> SettingsPayload(EmoteEffectsSettings settings)
    {
        var seasonal = settings.Seasonal;
        var (season, customImage) = Resolve(seasonal);
        return new()
        {
            ["season"] = season,
            ["customImage"] = customImage,
            ["chance"] = seasonal.Chance,
            ["scale"] = seasonal.Scale,
            ["offsetX"] = seasonal.OffsetX,
            ["offsetY"] = seasonal.OffsetY,
            ["ambient"] = seasonal.Ambient,
            ["comboCounter"] = settings.Combo.Enabled && settings.Combo.ShowCounter,
            ["serverTime"] = _clock.GetUtcNow().ToUnixTimeMilliseconds(),
        };
    }

    public async Task<int> SpawnAsync(EmoteSpawnRequest request)
    {
        if (!_active) return 0;
        if (!EmoteEffectKinds.IsKnown(request.Effect)) throw new ArgumentException($"Unknown emote effect '{request.Effect}'.");
        var settings = await CurrentAsync();
        var splosion = request.Effect == EmoteEffectKinds.Splosion;
        var effect = splosion ? settings.SplosionStyles[Random.Shared.Next(settings.SplosionStyles.Count)] : request.Effect;
        var style = settings.StyleFor(effect);
        var blocked = settings.BlockedEmotes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var emotes = (request.Emotes.Count > 0 ? request.Emotes : await FallbackEmotesAsync(settings))
            .Where(emote => !blocked.Contains(emote.Name) && !blocked.Contains(emote.Url)).ToList();
        if (emotes.Count == 0) return 0;

        var fromChat = request.Source is EmoteEffectSources.Command or EmoteEffectSources.Passive;
        var text = request.Effect == EmoteEffectKinds.Spell
            ? CleanSpellText(request.Text, fromChat ? settings.MaxSpellLength : SpellMaxLength)
            : null;
        if (request.Effect == EmoteEffectKinds.Spell && string.IsNullOrEmpty(text)) return 0;

        // Spell Text needs one emote per dot of its letters to be readable; its length limit keeps that in check.
        // A Splosion from its chat command skips the per-effect and per-second caps; the overlay's Max on screen still applies.
        var count = text != null ? text.Count(c => c != ' ') * SpellDotsPerLetter
            : effect == EmoteEffectKinds.Stamp ? 1
            : Math.Clamp(request.Count ?? (splosion ? settings.StyleFor(EmoteEffectKinds.Splosion).Count : style.Count), 1, 500);
        var budgeted = !request.IgnoreLimits && text == null && !(splosion && request.Source == EmoteEffectSources.Command);
        if (budgeted)
        {
            count = Math.Min(count, settings.MaxCountPerEffect);
            count = TakeBudget(count, settings.SpawnBudgetPerSecond);
            if (count == 0) return 0;
        }

        var now = _clock.GetUtcNow();
        var sent = await SendAsync("Spawn", new Dictionary<string, object>
        {
            ["id"] = Guid.NewGuid().ToString("N"),
            ["effect"] = effect,
            ["source"] = request.Source,
            ["emotes"] = Interleave(emotes).Take(50).Select(emote => new Dictionary<string, string> { ["name"] = emote.Name, ["url"] = emote.Url }).ToList(),
            ["count"] = count,
            ["durationMs"] = Math.Clamp(request.DurationMs ?? style.DurationMs, 500, 60000),
            ["size"] = Math.Clamp(request.Size ?? style.Size, 8, 1080),
            ["sizeVariance"] = style.SizeVariance,
            ["speed"] = style.Speed,
            ["spin"] = request.Spin is { } spin && EmoteSpinModes.All.Contains(spin) ? spin : style.Spin,
            ["wobble"] = style.Wobble,
            ["pulse"] = style.Pulse,
            ["fade"] = style.Fade,
            ["glow"] = style.Glow,
            ["rainbow"] = style.Rainbow,
            ["tilt"] = style.Tilt,
            ["randomness"] = style.Randomness,
            ["seasonal"] = style.Seasonal,
            ["text"] = text ?? "",
            ["sentAt"] = now.ToUnixTimeMilliseconds(),
            ["maxAgeMs"] = MaxAgeMs,
        });
        if (sent) return count;
        if (budgeted) RefundBudget(count, settings.SpawnBudgetPerSecond);
        return 0;
    }

    // Repeats stay, but every different emote comes before the second copy of any, so trimming the list keeps them all.
    internal static IEnumerable<EmoteImage> Interleave(IEnumerable<EmoteImage> emotes)
    {
        var groups = emotes.GroupBy(emote => emote.Name).Select(group => group.ToList()).ToList();
        for (var round = 0; groups.Any(group => round < group.Count); round++)
            foreach (var group in groups.Where(group => round < group.Count))
                yield return group[round];
    }

    public Task<bool> ClearAsync()
    {
        Combos.Reset();
        return SendAsync("Clear", new Dictionary<string, object>());
    }

    public async Task HandleChatAsync(ChatMessageEventArgs message)
    {
        if (!_active) return;
        if (!message.IsBroadcaster && knownBots.IsStreamerOrBot(message.Name)) return;
        if (await IsOwnCommandAsync(message.Message)) return;
        var settings = await CurrentAsync();
        if (!settings.PassiveEnabled && !settings.Combo.Enabled) return;
        if (settings.IgnoreKnownBots && knownBots.IsKnownBot(message.Name)) return;

        var emotes = await ExtractAllowedAsync(message, settings);
        if (emotes.Count == 0) return;

        if (settings.PassiveEnabled && MeetsRank(message, settings.PassiveMinimumRank) && PassiveCooldownReady(message.UserId, settings))
        {
            var passive = (settings.CountDuplicates ? emotes : emotes.DistinctBy(emote => emote.Name).ToList())
                .Take(settings.MaxEmotesPerMessage).ToList();
            var spell = settings.PassiveEffect == EmoteEffectKinds.Spell;
            foreach (var emote in passive)
                await SpawnAsync(new EmoteSpawnRequest(settings.PassiveEffect, [emote], EmoteEffectSources.Passive,
                    Count: spell ? null : 1, Text: spell ? emote.Name : null));
        }

        foreach (var update in Combos.Record(emotes, settings.Combo))
            await HandleComboAsync(update, message, settings);
    }

    public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
    {
        var command = CommandHandler.GetCommand(e.Command);
        if (command == null) return CommandResult.NoOp();
        var name = command.CommandProperties.CommandName;
        if (name == ClearCommandName)
        {
            return await ClearAsync() ? CommandResult.Ok() : CommandResult.SkipCooldown("No overlay connected.");
        }

        var kind = EmoteEffectKinds.All.FirstOrDefault(candidate => EmoteEffectKinds.CommandFor(candidate) == name);
        if (kind == null) return CommandResult.NoOp();
        var settings = await CurrentAsync();
        var emotes = await ExtractAllowedAsync(e, settings);
        if (emotes.Count == 0 && settings.CommandsRequireEmotes)
            return await UsageAsync(e, settings, kind == EmoteEffectKinds.Spell
                ? $"Usage: !{e.Command} <text> <emotes>"
                : $"Usage: !{e.Command} <emotes> [count]");
        var emoteNames = emotes.Select(emote => emote.Name).ToHashSet(StringComparer.Ordinal);
        var words = e.Args.Where(arg => !emoteNames.Contains(arg)).ToList();

        string? text = null;
        int? count = null;
        if (kind == EmoteEffectKinds.Spell)
        {
            text = string.Join(' ', words);
            var cleaned = CleanSpellText(text, SpellMaxLength + 1);
            if (string.IsNullOrEmpty(cleaned))
                return await UsageAsync(e, settings, $"Usage: !{e.Command} <text> [emotes]. Letters, numbers and spaces, up to {settings.MaxSpellLength}.");
            if (cleaned.Length > settings.MaxSpellLength)
                logger.LogInformation("Spell Text from {User} cut to {Max} characters", LogSanitizer.Clean(e.Name), settings.MaxSpellLength);
        }
        else if (words.Count > 0 && int.TryParse(words[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
        {
            count = parsed;
        }

        var spawned = await SpawnAsync(new EmoteSpawnRequest(kind, emotes, EmoteEffectSources.Command, Count: count, Text: text));
        return spawned > 0 ? CommandResult.Ok() : CommandResult.SkipCooldown("No emotes to show.");
    }

    private async Task<bool> IsOwnCommandAsync(string message)
    {
        if (!message.StartsWith('!')) return false;
        var name = message[1..].Split(' ', 2)[0].ToLowerInvariant();
        if (name.Length == 0) return false;
        var alias = await base.dispatcher.Send(new GetAliasByName(name));
        return CommandHandler.GetCommand(alias?.CommandName ?? name)?.CommandService == this;
    }

    private async Task<CommandResult> UsageAsync(CommandEventArgs e, EmoteEffectsSettings settings, string usage)
    {
        if (settings.ReplyWithUsage) await ServiceBackbone.ResponseWithMessage(e, usage);
        return CommandResult.Fail(usage);
    }

    public async Task<List<EmoteImage>> ResolveEmotesAsync(IEnumerable<string> namesOrUrls)
    {
        var result = new List<EmoteImage>();
        foreach (var raw in namesOrUrls)
        {
            var item = raw.Trim();
            if (item.Length == 0) continue;
            if (IsImageUrl(item))
            {
                result.Add(new EmoteImage(item, item));
                continue;
            }
            var url = await emoteService.ResolveEmoteUrlAsync(item);
            if (url != null) result.Add(new EmoteImage(item, url));
            else logger.LogDebug("Emote effect skipped unknown emote {Emote}", LogSanitizer.Clean(item));
        }
        return result;
    }

    public static List<string> SplitList(string value) =>
        value.Split([',', ' ', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private async Task HandleComboAsync(EmoteComboUpdate update, ChatMessageEventArgs message, EmoteEffectsSettings settings)
    {
        var combo = settings.Combo;
        if (combo.ShowCounter)
        {
            await SendAsync("Combo", new Dictionary<string, object>
            {
                ["name"] = update.Emote.Name,
                ["url"] = update.Emote.Url,
                ["count"] = update.Count,
                ["position"] = combo.CounterPosition,
                ["windowMs"] = combo.WindowSeconds * 1000,
                ["sentAt"] = _clock.GetUtcNow().ToUnixTimeMilliseconds(),
                ["maxAgeMs"] = MaxAgeMs,
            });
        }
        if (combo.LevelEffects && update.Level != null)
            await SpawnAsync(new EmoteSpawnRequest(update.Level.Effect, [update.Emote], EmoteEffectSources.Combo, Text: update.Emote.Name));
        if (combo.FireTrigger && (update.Started || update.Level != null))
        {
            await triggers.TriggerDefaultCommandEventAsync(ComboCommandName, DefaultCommandEventTypes.EmoteCombo, new CommandEventArgs
            {
                Command = ComboCommandName,
                Name = message.Name,
                DisplayName = message.DisplayName,
                UserId = message.UserId,
                IsSub = message.IsSub,
                IsMod = message.IsMod,
                IsVip = message.IsVip,
                IsBroadcaster = message.IsBroadcaster,
                Arg = update.Emote.Name,
                Args = [update.Emote.Name],
                EmoteUrl = update.Emote.Url,
                SkipCost = true,
                SkipLock = true,
            }, ComboVariables(update.Emote, update.Count));
        }
    }

    public static Dictionary<string, string> ComboVariables(EmoteImage emote, int count) => new()
    {
        ["Emote"] = emote.Name,
        ["EmoteUrl"] = emote.Url,
        ["ComboCount"] = count.ToString(CultureInfo.InvariantCulture),
    };

    private async Task<List<EmoteImage>> ExtractAllowedAsync(BaseChatEventArgs message, EmoteEffectsSettings settings)
    {
        var blocked = settings.BlockedEmotes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return (await ChatEmoteExtractor.ExtractAsync(message.Fragments, emoteService))
            .Where(emote => settings.Providers.Contains(emote.Provider) && !blocked.Contains(emote.Name) && !blocked.Contains(emote.Url))
            .Select(emote => new EmoteImage(emote.Name, emote.Url))
            .ToList();
    }

    private async Task<IReadOnlyList<EmoteImage>> FallbackEmotesAsync(EmoteEffectsSettings settings)
    {
        var configured = await ResolveEmotesAsync(settings.FallbackEmotes);
        if (configured.Count > 0 || !settings.FallbackRandomChannelEmotes) return configured;

        var all = await emoteService.GetEmotesAsync();
        var channel = (await emoteService.GetChannelEmotePrioritiesAsync()).Keys.Where(all.ContainsKey).ToList();
        var pool = channel.Count > 0 ? channel : all.Keys.ToList();
        var blocked = settings.BlockedEmotes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return pool.Where(name => !blocked.Contains(name)).OrderBy(_ => Random.Shared.Next()).Take(5)
            .Select(name => new EmoteImage(name, all[name])).ToList();
    }

    private void RefundBudget(int count, int perSecond)
    {
        lock (_budgetLock) _tokens = Math.Min(perSecond * 2d, _tokens + count);
    }

    private int TakeBudget(int requested, int perSecond)
    {
        lock (_budgetLock)
        {
            var now = _clock.GetUtcNow();
            var capacity = perSecond * 2d;
            if (_tokens < 0) _tokens = capacity;
            else _tokens = Math.Min(capacity, _tokens + (now - _lastRefill).TotalSeconds * perSecond);
            _lastRefill = now;
            var granted = (int)Math.Min(requested, Math.Floor(_tokens));
            _tokens -= granted;
            return granted;
        }
    }

    private bool PassiveCooldownReady(string userId, EmoteEffectsSettings settings)
    {
        if (settings.PassiveUserCooldownSeconds <= 0 || string.IsNullOrEmpty(userId)) return true;
        var now = _clock.GetUtcNow();
        if (_passiveCooldowns.TryGetValue(userId, out var until) && until > now) return false;
        _passiveCooldowns[userId] = now.AddSeconds(settings.PassiveUserCooldownSeconds);
        if (_passiveCooldowns.Count > 5000)
        {
            foreach (var expired in _passiveCooldowns.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToList())
                _passiveCooldowns.TryRemove(expired, out _);
        }
        return true;
    }

    private static bool MeetsRank(BaseChatEventArgs message, string rank) => rank switch
    {
        "subscriber" => message.IsSubOrHigher(),
        "vip" => message.IsVip || message.IsMod || message.IsBroadcaster,
        "moderator" => message.IsMod || message.IsBroadcaster,
        _ => true,
    };

    public const int SpellMaxLength = 30;
    private const int SpellDotsPerLetter = 20;

    public static string CleanSpellText(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var builder = new StringBuilder();
        foreach (var character in text.Trim().ToUpperInvariant())
        {
            if (builder.Length >= maxLength) break;
            if (char.IsAsciiLetterOrDigit(character) || (character is ' ' or '!' or '?' && builder.Length > 0)) builder.Append(character);
        }
        return builder.ToString().Trim();
    }

    private static bool IsImageUrl(string value) =>
        value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith('/');

    private Task<bool> SendAsync(string type, Dictionary<string, object> data) =>
        messenger.TryAddToQueue(new WsEvent { Event = new WsEventType { Source = ModuleNameValue, Type = type }, Data = data });
}
