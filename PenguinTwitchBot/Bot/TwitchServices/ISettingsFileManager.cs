namespace PenguinTwitchBot.Bot.TwitchServices
{
    public interface ISettingsFileManager
    {
        Task AddOrUpdateAppSetting<T>(string sectionPathKey, T value);
        Task AddOrUpdateAppSettings(IEnumerable<KeyValuePair<string, object?>> settings);
        /// <summary>Creates the secrets file. It only appears once it is complete.</summary>
        Task CreateAppSettings(IEnumerable<KeyValuePair<string, object?>> settings);
        Task AddOrUpdateMainAppSetting<T>(string sectionPathKey, T value);
    }
}
