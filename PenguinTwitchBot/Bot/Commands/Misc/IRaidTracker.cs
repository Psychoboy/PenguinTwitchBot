namespace PenguinTwitchBot.Bot.Commands.Misc
{
    public interface IRaidTracker
    {
        Task<List<RaidHistoryItem>> GetDisplayHistoryAsync(bool includeLiveTeamMembers);
        Task RemoveRaidHistory(RaidHistoryEntry raidHistoryEntry);
        Task<int> PruneRaidHistory(DateTime olderThanUtc);
        Task<CommandResult> Raid(string targetUser);
    }
}
