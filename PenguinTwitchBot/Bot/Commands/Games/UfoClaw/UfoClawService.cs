using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Notifications;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;

namespace PenguinTwitchBot.Bot.Commands.Games.UfoClaw;

public interface IUfoClawService
{
    Task<UfoClawDocument> GetAsync();
    Task<object> GetOverlayAsync();
    Task<bool> AcknowledgeAnimationAsync(Guid grabId);
    Task SaveSettingsAsync(UfoClawSettings settings);
    Task UpdateSettingsAsync(Action<UfoClawSettings> update);
    Task ControlAsync(string operation, string mode = "prizes", string prizeSetId = "", CommandEventArgs? caller = null);
}

public sealed class UfoClawService(
    IServiceBackbone backbone, ICommandHandler commands, IPenguinDispatcher dispatcher,
    IUfoClawStore store, IWebSocketMessenger messenger, IDefaultCommandTriggerService triggers,
    ILogger<UfoClawService> logger, TimeProvider? timeProvider = null, Analytics.IUsageTracker? usageTracker = null,
    Records.IPrizeWinnerService? prizeWinners = null)
    : BaseCommandService(backbone, commands, "UfoClaw", dispatcher), IUfoClawService, IHostedService
{
    public const string CommandName = "joinclaw";
    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private UfoClawDocument? _document;
    private CancellationTokenSource? _cancellation;
    private Task? _scheduler;
    private bool _active = true;

    public override Task Register() => RegisterDefaultCommand(CommandName, this, ModuleName, Rank.Viewer, userCooldown: 2,
        description: "Join the open UFO claw viewer draw.");

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _active = true;
        await Register();
        await GetAsync();
        await ControlAsync("hide");
        _cancellation = new CancellationTokenSource();
        _scheduler = ScheduleAsync(_cancellation.Token);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _active = false;
        if (_cancellation != null)
        {
            await _cancellation.CancelAsync();
            if (_scheduler != null) await _scheduler.WaitAsync(cancellationToken);
            _cancellation.Dispose();
            _cancellation = null;
        }
        await BroadcastAsync(await GetAsync());
    }

    private async Task ScheduleAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250), _clock);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try { await TickAsync(); }
                catch (Exception exception) { logger.LogError(exception, "UFO claw completion failed; will retry state processing."); }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    public async Task<UfoClawDocument> GetAsync()
    {
        await _lock.WaitAsync();
        try
        {
            _document ??= await store.LoadAsync();
            var copy = UfoClawStore.Copy(_document);
            copy.Visible &= _active && copy.Settings.Enabled;
            return copy;
        }
        finally { _lock.Release(); }
    }

    public async Task<object> GetOverlayAsync() => OverlayState(await GetAsync());

    public async Task<bool> AcknowledgeAnimationAsync(Guid grabId)
    {
        UfoClawDocument? updated = null;
        await _lock.WaitAsync();
        try
        {
            _document ??= await store.LoadAsync();
            if (_document.Grab?.Id != grabId) return false;
            if (_document.Grab.OverlayAnimationAcknowledged || _document.Grab.Completed) return true;
            var next = UfoClawStore.Copy(_document);
            next.Grab!.OverlayAnimationAcknowledged = true;
            next.Grab.OverlayAnimationAcknowledgedAtUtc = _clock.GetUtcNow();
            next.Revision++;
            await store.SaveAsync(next);
            _document = updated = next;
        }
        finally { _lock.Release(); }
        if (updated != null) await BroadcastAsync(updated);
        if (updated != null) await TickAsync();
        return true;
    }

    private bool Busy(UfoClawDocument document)
    {
        if (document.Grab is not { } grab) return false;
        var now = _clock.GetUtcNow();
        var animationEnd = grab.StartedAtUtc.AddSeconds(grab.Rules.DurationSeconds);
        var revealEnd = (grab.CompletedAtUtc ?? animationEnd).AddSeconds(grab.Rules.RevealSeconds);
        if (grab.Completed) return now < revealEnd;
        if (grab.OverlayAnimationAcknowledged)
            return now < (grab.OverlayAnimationAcknowledgedAtUtc ?? animationEnd).AddSeconds(grab.Rules.RevealSeconds);
        return false;
    }

    public static List<UfoClawEntry> Eligible(UfoClawDocument document)
    {
        var key = document.Mode == "viewers" ? "viewers" : document.PrizeSetId;
        var entries = document.Mode == "viewers" ? document.Viewers : document.Settings.PrizeSets.FirstOrDefault(set => set.Id == key)?.Entries ?? [];
        document.Removed.TryGetValue(key, out var removed);
        return entries.Where(entry => entry.Enabled && entry.Weight > 0 && removed?.Contains(entry.Id) != true).ToList();
    }

    private Task MutateAsync(Action<UfoClawDocument> mutation) => TryMutateAsync(document =>
    {
        mutation(document);
        return true;
    });

    private async Task TryMutateAsync(Func<UfoClawDocument, bool> mutation)
    {
        UfoClawDocument next;
        await _lock.WaitAsync();
        try
        {
            _document ??= await store.LoadAsync();
            next = UfoClawStore.Copy(_document);
            if (!mutation(next)) return;
            next.Revision++;
            await store.SaveAsync(next);
            _document = next;
        }
        finally { _lock.Release(); }
        await BroadcastAsync(next);
    }

    public Task SaveSettingsAsync(UfoClawSettings settings)
    {
        UfoClawStore.ValidateSettings(settings);
        return MutateAsync(document => document.Settings = UfoClawStore.Copy(settings));
    }

    public Task UpdateSettingsAsync(Action<UfoClawSettings> update) =>
        MutateAsync(document =>
        {
            var next = UfoClawStore.Copy(document.Settings);
            update(next);
            UfoClawStore.ValidateSettings(next);
            document.Settings = next;
        });

    public async Task ControlAsync(string operation, string mode = "prizes", string prizeSetId = "", CommandEventArgs? caller = null)
    {
        if (!_active) throw new InvalidOperationException("UFO Claw is disabled.");
        await TickAsync();
        var prizeGrab = false;
        string? announcement = null;
        await MutateAsync(document =>
        {
            if (!document.Settings.Enabled && operation != "hide") throw new InvalidOperationException("UFO Claw is disabled in settings.");
            if (operation is "open" or "reset" && Busy(document)) throw new InvalidOperationException("The claw is busy.");
            switch (operation)
            {
                case "show":
                    if (Busy(document))
                    {
                        if (mode != document.Mode || (mode == "prizes" && prizeSetId != document.PrizeSetId)) throw new InvalidOperationException("The claw is busy.");
                        document.Visible = true;
                        break;
                    }
                    if (mode is not ("prizes" or "viewers")) throw new ArgumentException("Select prizes or viewers.");
                    if (mode == "prizes" && !document.Settings.PrizeSets.Any(set => set.Id == prizeSetId)) throw new ArgumentException("Select an existing prize set.");
                    document.Mode = mode;
                    document.PrizeSetId = prizeSetId;
                    document.Grab = null;
                    document.Visible = true;
                    break;
                case "hide":
                    document.Visible = false;
                    if (document.Grab is { Completed: false, OverlayAnimationAcknowledged: false } grab)
                    {
                        grab.OverlayAnimationAcknowledged = true;
                        grab.OverlayAnimationAcknowledgedAtUtc = _clock.GetUtcNow();
                    }
                    break;
                case "open":
                    document.Viewers.Clear();
                    document.Removed.Remove("viewers");
                    document.EntriesOpen = true;
                    document.Mode = "viewers";
                    document.Grab = null;
                    document.Visible = true;
                    if (document.Settings.AnnounceSessionStatusInChat) announcement = document.Settings.Messages.EntriesOpen;
                    break;
                case "close":
                    if (document.EntriesOpen && document.Settings.AnnounceSessionStatusInChat)
                        announcement = Format(document.Settings.Messages.EntriesClose, ("count", Number(document.Viewers.Count)));
                    document.EntriesOpen = false;
                    break;
                case "reset": document.Removed.Remove(document.Mode == "viewers" ? "viewers" : document.PrizeSetId); document.Grab = null; break;
                case "grab":
                    if (Busy(document)) throw new InvalidOperationException("The claw is busy.");
                    var entries = Eligible(document);
                    var index = UfoClawDraw.Select(entries, RandomNumberGenerator.GetInt32(int.MaxValue) / (decimal)int.MaxValue);
                    document.Grab = new UfoClawGrab
                    {
                        StartedAtUtc = _clock.GetUtcNow(), Mode = document.Mode, PrizeSetId = document.PrizeSetId,
                        PrizeSetName = document.Mode == "viewers" ? "Viewers" : document.Settings.PrizeSets.First(set => set.Id == document.PrizeSetId).Name,
                        Entries = UfoClawStore.Copy(entries), WinningIndex = index,
                        Rules = UfoClawStore.Copy(document.Settings) with { PrizeSets = [] },
                        CallerUserId = caller?.UserId ?? "", CallerLogin = caller?.Name ?? "system", CallerDisplayName = caller?.DisplayName ?? "System"
                    };
                    document.Visible = true;
                    prizeGrab = document.Mode == "prizes";
                    if (document.Settings.AnnounceSessionStatusInChat)
                        announcement = Format(document.Settings.Messages.GrabStart, ("count", Number(entries.Count)), ("set", document.Grab.PrizeSetName));
                    break;
                default: throw new ArgumentException("Unknown UFO claw operation.");
            }
        });
        await AnnounceAsync(announcement);
        if (operation == "hide") await TickAsync();
        if (prizeGrab && !string.IsNullOrWhiteSpace(caller?.UserId))
            usageTracker?.Record(Analytics.UsageCategories.Minigame, Analytics.UsageGameNames.Resolve(ModuleName), caller.UserId);
    }

    public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs eventArgs)
    {
        if (!string.Equals(CommandHandler.GetCommandDefaultName(eventArgs.Command), CommandName, StringComparison.OrdinalIgnoreCase)) return CommandResult.Ok();
        if (!_active || ServiceBackbone.IsKnownBot(eventArgs.Name) || string.IsNullOrWhiteSpace(eventArgs.UserId)) return CommandResult.Ok();
        var result = await JoinAsync(eventArgs);
        var document = await GetAsync();
        var messages = document.Settings.Messages;
        var reply = result switch
        {
            UfoClawJoinResult.Joined => messages.Joined,
            UfoClawJoinResult.AlreadyJoined => messages.AlreadyJoined,
            UfoClawJoinResult.Full => messages.EntriesFullReply,
            _ => messages.EntriesClosedReply
        };
        await RespondWithMessage(eventArgs, Format(reply, ("count", Number(document.Viewers.Count)),
            ("max", UfoClawStore.MaxEntries.ToString("N0", CultureInfo.InvariantCulture)), ("user", eventArgs.DisplayName)));
        return CommandResult.Ok();
    }

    public async Task<UfoClawJoinResult> JoinAsync(CommandEventArgs viewer)
    {
        if (ServiceBackbone.IsKnownBot(viewer.Name) || string.IsNullOrWhiteSpace(viewer.UserId)) throw new InvalidOperationException("A viewer identity is required.");
        var result = UfoClawJoinResult.Closed;
        await TryMutateAsync(document =>
        {
            if (!_active || !document.Settings.Enabled || !document.EntriesOpen) return false;
            if (document.Viewers.Any(entry => entry.UserId == viewer.UserId))
            {
                result = UfoClawJoinResult.AlreadyJoined;
                return false;
            }
            if (document.Viewers.Count >= UfoClawStore.MaxEntries)
            {
                result = UfoClawJoinResult.Full;
                return false;
            }
            document.Viewers.Add(new UfoClawEntry { Id = viewer.UserId, UserId = viewer.UserId, Login = viewer.Name, Label = viewer.DisplayName, Weight = 1 });
            result = UfoClawJoinResult.Joined;
            return true;
        });
        return result;
    }

    public async Task TickAsync()
    {
        UfoClawGrab? resolved = null;
        UfoClawDocument? updated = null;
        await _lock.WaitAsync();
        try
        {
            _document ??= await store.LoadAsync();
            var current = _document;
            if (current.Grab is not { } currentGrab) return;
            var now = _clock.GetUtcNow();
            var shouldResolve = !currentGrab.Completed && currentGrab.OverlayAnimationAcknowledged;
            var currentHoldStart = currentGrab.OverlayAnimationAcknowledgedAtUtc ?? currentGrab.CompletedAtUtc ??
                currentGrab.StartedAtUtc.AddSeconds(currentGrab.Rules.DurationSeconds);
            var shouldAutoHide = currentGrab.Completed && currentGrab.Rules.AutoHide && current.Visible &&
                now >= currentHoldStart.AddSeconds(currentGrab.Rules.RevealSeconds);
            if (!shouldResolve && !shouldAutoHide) return;

            var next = UfoClawStore.Copy(current);
            var grab = next.Grab!;
            if (shouldResolve)
            {
                grab.Completed = true;
                grab.CompletedAtUtc = now;
                grab.DispatchClaimed = true;
                if (grab.Rules.RemoveWinners)
                {
                    var key = grab.Mode == "viewers" ? "viewers" : grab.PrizeSetId;
                    if (!next.Removed.TryGetValue(key, out var removed)) next.Removed[key] = removed = [];
                    removed.Add(grab.Winner.Id);
                }
                resolved = grab;
            }
            var revealHoldStart = grab.OverlayAnimationAcknowledgedAtUtc ?? grab.CompletedAtUtc ??
                grab.StartedAtUtc.AddSeconds(grab.Rules.DurationSeconds);
            if (grab.Completed && grab.Rules.AutoHide && now >= revealHoldStart.AddSeconds(grab.Rules.RevealSeconds) && next.Visible)
                next.Visible = false;
            next.Revision++;
            await store.SaveAsync(next);
            _document = updated = next;
        }
        finally { _lock.Release(); }
        if (updated != null) await BroadcastAsync(updated);
        if (resolved != null)
        {
            if (updated!.Settings.AnnounceSessionStatusInChat) await AnnounceAsync(ResultMessage(resolved.Rules.Messages, resolved));
            try
            {
                var winner = resolved.Winner;
                var viewerMode = resolved.Mode == "viewers";
                await triggers.TriggerDefaultCommandEventAsync(CommandName, DefaultCommandEventTypes.UfoClawResult, new CommandEventArgs
                {
                    Command = CommandName, Arg = winner.Label, Args = [winner.Label],
                    UserId = viewerMode ? winner.UserId ?? "" : resolved.CallerUserId,
                    Name = viewerMode ? winner.Login ?? "" : resolved.CallerLogin,
                    DisplayName = viewerMode ? winner.Label : resolved.CallerDisplayName, FromOwnChannel = true
                }, ResultVariables(resolved));
            }
            catch (Exception exception) { logger.LogError(exception, "UFO claw {GrabId} result dispatch failed after its persistent claim; manual review required.", resolved.Id); }

            if (prizeWinners != null)
            {
                var isViewer = resolved.Mode == "viewers";
                await prizeWinners.RecordAsync(new()
                {
                    Game = Records.PrizeGames.UfoClaw,
                    SourceName = resolved.PrizeSetName,
                    Label = resolved.Winner.Label,
                    Value = resolved.Winner.Value,
                    UserId = isViewer ? resolved.Winner.UserId : null,
                    Username = isViewer ? resolved.Winner.Login : null
                });
            }
        }
    }

    private async Task AnnounceAsync(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        try { await ServiceBackbone.SendChatMessage(message); }
        catch (Exception exception) { logger.LogError(exception, "Unable to send the UFO claw chat message."); }
    }

    private static string ResultMessage(UfoClawMessageSettings messages, UfoClawGrab grab) =>
        FormatResult(grab.Mode == "viewers" ? messages.ViewerResult : messages.PrizeResult, grab);

    private static string OverlayResultText(UfoClawGrab grab) =>
        FormatResult(grab.Mode == "viewers" ? grab.Rules.Messages.OverlayViewerResult : grab.Rules.Messages.OverlayPrizeResult, grab);

    private static string FormatResult(string? template, UfoClawGrab grab) => Format(template,
        ("count", Number(grab.Entries.Count)), ("set", grab.PrizeSetName), ("value", grab.Winner.Value), ("winner", grab.Winner.Label));

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Format(string? template, params (string Name, string Value)[] placeholders) =>
        placeholders.Aggregate(template ?? "", (text, placeholder) =>
            text.Replace($"{{{placeholder.Name}}}", placeholder.Value, StringComparison.OrdinalIgnoreCase));

    public static Dictionary<string, string> ResultVariables(UfoClawGrab grab) => new()
    {
        ["GrabId"] = grab.Id.ToString(), ["OperationId"] = grab.Id.ToString(), ["Mode"] = grab.Mode,
        ["UfoClawResult"] = grab.Winner.Label, ["WinningLabel"] = grab.Winner.Label, ["WinningValue"] = grab.Winner.Value,
        ["WinningEntryId"] = grab.Winner.Id, ["WinningIndex"] = grab.WinningIndex.ToString(CultureInfo.InvariantCulture),
        ["PrizeSetId"] = grab.PrizeSetId, ["PrizeSetName"] = grab.PrizeSetName,
        ["WinningUserId"] = grab.Winner.UserId ?? "", ["WinningLogin"] = grab.Winner.Login ?? "",
        ["WinningDisplayName"] = grab.Mode == "viewers" ? grab.Winner.Label : "", ["IsViewerDraw"] = (grab.Mode == "viewers").ToString().ToLowerInvariant(),
        ["EntriesCount"] = grab.Entries.Count.ToString(CultureInfo.InvariantCulture), ["RemovedAfterWin"] = grab.Rules.RemoveWinners.ToString().ToLowerInvariant(),
        ["WinningMessage"] = ResultMessage(grab.Rules.Messages, grab)
    };

    public object OverlayState(UfoClawDocument document) => new
    {
        type = "ufo_state", revision = document.Revision, serverNowUtc = _clock.GetUtcNow(), visible = document.Visible && _active && document.Settings.Enabled,
        entriesOpen = document.EntriesOpen, mode = document.Mode,
        entries = document.Grab?.Entries ?? Eligible(document),
        settings = document.Grab is { } grab
            ? grab.Rules with
            {
                PitBackgroundEnabled = document.Settings.PitBackgroundEnabled,
                LeftSafeGapPixels = document.Settings.LeftSafeGapPixels,
                RightSafeGapPixels = document.Settings.RightSafeGapPixels
            }
            : document.Settings with { PrizeSets = [] },
        grab = document.Grab == null ? null : new { document.Grab.Id, document.Grab.StartedAtUtc, document.Grab.WinningIndex, document.Grab.Completed, ResultText = OverlayResultText(document.Grab) }
    };

    private async Task BroadcastAsync(UfoClawDocument document)
    {
        try { await messenger.AddToQueue(WsTopics.UfoClaw, JsonSerializer.Serialize(OverlayState(document), UfoClawStore.JsonOptions)); }
        catch (Exception exception) { logger.LogError(exception, "Unable to broadcast UFO claw state; clients can recover from the snapshot."); }
    }
}