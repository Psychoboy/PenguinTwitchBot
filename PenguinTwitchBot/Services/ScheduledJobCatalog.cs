namespace PenguinTwitchBot.Services;

// Core jobs always run; only their schedule can change.
public sealed record ScheduledJobDefinition(string Name, string Label, string DefaultCron, bool SupportsRunOnStartup, string? Note = null, bool IsCore = false);

public static class ScheduledJobCatalog
{
    public static readonly IReadOnlyList<ScheduledJobDefinition> Jobs =
    [
        new(IScheduledJobSettingsService.TriggerBackupJobName, "Trigger Backup", "0 0 12 * * ?", false),
        new(IScheduledJobSettingsService.CleanupClipsJobName, "Cleanup Clips", "0 0 12 * * ?", true),
        new(IScheduledJobSettingsService.CleanupChatLogsJobName, "Cleanup Chat Logs", "0 0 13 * * ?", true),
        new(IScheduledJobSettingsService.CleanupIpLogsJobName, "Cleanup IP Logs", "0 30 13 * * ?", true),
        new(IScheduledJobSettingsService.CleanupCooldownsJobName, "Cleanup Expired Cooldowns", "0 0/30 * * * ?", true),
        new(IScheduledJobSettingsService.TtsCleanupJobName, "TTS Audio Cleanup", "0 0 * * * ?", true),
        new(IScheduledJobSettingsService.UpdateDiscordEventsJobName, "Update Discord Events", "0 0/5 * * * ?", false),
        new(IScheduledJobSettingsService.PostScheduleJobName, "Post Schedule", "0 0 9 ? * MON", false),
        new(IScheduledJobSettingsService.UpdatePostedScheduleJobName, "Update Posted Schedule", "0 0 10 * * ?", false),
        new(IScheduledJobSettingsService.ValidationSanityCheckJobName, "Validation Sanity Check", "0 0 5 * * ?", false),
        new(IScheduledJobSettingsService.RefreshEmoteCacheJobName, "Refresh Emote Cache", "0 0 3 * * ?", false),
        new(IScheduledJobSettingsService.UpdateRolesJobName, "Update Roles", "0 0 * * * ?", false,
            "Gets editors, moderators, VIPs and subscribers from Twitch. It also takes bot access away from people who are no longer editors or moderators, so it can't be turned off.", IsCore: true),
        new(IScheduledJobSettingsService.SyncSubscribersJobName, "Sync Subscribers", "0 0 4 * * ?", true,
            "Scheduled runs only sync if a disconnect occurred since the last sync."),
    ];

    public static ScheduledJobDefinition? Find(string? name) =>
        Jobs.FirstOrDefault(j => string.Equals(j.Name, name, StringComparison.Ordinal));
}
