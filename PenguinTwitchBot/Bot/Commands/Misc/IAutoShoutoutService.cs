namespace PenguinTwitchBot.Bot.Commands.Misc
{
    public interface IAutoShoutoutService
    {
        Task<List<AutoShoutout>> GetAutoShoutoutsAsync();
        Task<AutoShoutout?> GetAutoShoutoutAsync(Guid id);
        Task AddAutoShoutout(AutoShoutout autoShoutout);
        Task UpdateAutoShoutoutAsync(AutoShoutout autoShoutout);
        Task DeleteAutoShoutout(AutoShoutout autoShoutout);
    }
}
