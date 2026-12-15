namespace PenguinTwitchBot.Bot.Commands.Shoutout;

public interface IShoutoutSettingsService
{
    Task<ShoutoutSettings> GetAsync();
    Task SaveAsync(ShoutoutSettings settings);
}
