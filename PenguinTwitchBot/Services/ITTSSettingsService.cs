
namespace PenguinTwitchBot.Services;

public interface ITTSSettingsService
{
    Task<int> GetKokoroThreadsAsync(int defaultValue = 2);
    Task SetKokoroThreadsAsync(int value);
    Task<IReadOnlyList<TtsPronunciation>> GetPronunciationsAsync();
    Task SetPronunciationsAsync(IReadOnlyList<TtsPronunciation> pronunciations);
}
