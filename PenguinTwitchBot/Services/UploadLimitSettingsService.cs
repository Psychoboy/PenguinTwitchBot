using Microsoft.Extensions.DependencyInjection;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Services;

public interface IUploadLimitSettingsService
{
    Task<int> GetMaxUploadSizeMbAsync();
    Task SetMaxUploadSizeMbAsync(int value);
}

public static class UploadLimits
{
    public const int DefaultMb = 50;
    public const int MaxMb = 100;

    /// <summary>Request ceiling for upload endpoints: the largest allowed file plus room for the multipart envelope.</summary>
    public const long MaxRequestBytes = (MaxMb + 1) * 1024L * 1024L;

    public static long ToBytes(int megabytes) => megabytes * 1024L * 1024L;
}

public class UploadLimitSettingsService(IServiceScopeFactory scopeFactory) : IUploadLimitSettingsService
{
    private const string SettingName = "MaxUploadSizeMb";

    public async Task<int> GetMaxUploadSizeMbAsync()
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
        return setting == null ? UploadLimits.DefaultMb : Math.Clamp(setting.IntSetting, 1, UploadLimits.MaxMb);
    }

    public async Task SetMaxUploadSizeMbAsync(int value)
    {
        value = Math.Clamp(value, 1, UploadLimits.MaxMb);
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await db.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
        if (setting == null)
        {
            await db.Settings.AddAsync(new Setting { Name = SettingName, DataType = Setting.DataTypeEnum.Int, IntSetting = value });
        }
        else
        {
            setting.IntSetting = value;
            db.Settings.Update(setting);
        }

        await db.SaveChangesAsync();
    }
}
