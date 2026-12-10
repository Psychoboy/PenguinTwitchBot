namespace PenguinTwitchBot.Bot.Commands.Moderation
{
    public interface IBlacklistService
    {
        List<WordFilter> GetBlackList();
        Task<WordFilter?> GetWordFilter(Guid id);
        Task AddBlacklist(WordFilter wordFilter);
        Task UpdateBlacklist(WordFilter wordFilter);
        Task DeleteBlacklist(WordFilter wordFilter);
    }
}
