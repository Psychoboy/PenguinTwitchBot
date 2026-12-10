namespace PenguinTwitchBot.Bot.TwitchServices
{
    public interface ISettingsFileManager
    {
        Task AddOrUpdateAppSetting<T>(string sectionPathKey, T value);
        Task AddOrUpdateAppSettings(IEnumerable<KeyValuePair<string, object?>> settings);
        Task AddOrUpdateMainAppSetting<T>(string sectionPathKey, T value);
        Task AddOrUpdateMainAppSettings(IEnumerable<KeyValuePair<string, object?>> settings);
    }
}
