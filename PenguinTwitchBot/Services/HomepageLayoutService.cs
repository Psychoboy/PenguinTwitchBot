using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Services;

public interface IHomepageLayoutService
{
    Task<(HomepageLayoutConfig Layout, string Revision)> GetLayoutWithRevisionAsync();
    Task<bool> TrySaveLayoutAsync(HomepageLayoutConfig layout, string? expectedRevision);
    Task<bool> TryResetLayoutAsync(string? expectedRevision);
}

public sealed class HomepageLayoutService(IServiceScopeFactory scopeFactory) : IHomepageLayoutService
{
    private const string SettingName = "HomepageLayout";
    internal const string DefaultRevision = "default";
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    internal static string ComputeRevision(string? storedJson) =>
        string.IsNullOrWhiteSpace(storedJson)
            ? DefaultRevision
            : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(storedJson)))[..16];

    private static HomepageLayoutConfig ParseLayout(string? storedJson)
    {
        if (string.IsNullOrWhiteSpace(storedJson))
        {
            return HomepageWidgetCatalog.CreateDefaultLayout();
        }

        try
        {
            return HomepageWidgetCatalog.Normalize(JsonSerializer.Deserialize<HomepageLayoutConfig>(storedJson, JsonOptions));
        }
        catch
        {
            return HomepageWidgetCatalog.CreateDefaultLayout();
        }
    }

    private async Task<string?> ReadStoredJsonAsync()
    {
        using var scope = scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await unitOfWork.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
        return setting?.StringSetting;
    }

    public async Task<(HomepageLayoutConfig Layout, string Revision)> GetLayoutWithRevisionAsync()
    {
        var json = await ReadStoredJsonAsync();
        return (ParseLayout(json), ComputeRevision(json));
    }

    public async Task<bool> TrySaveLayoutAsync(HomepageLayoutConfig layout, string? expectedRevision)
    {
        await WriteLock.WaitAsync();
        try
        {
            if (expectedRevision is not null && ComputeRevision(await ReadStoredJsonAsync()) != expectedRevision)
            {
                return false;
            }

            await SaveLayoutCoreAsync(layout);
            return true;
        }
        finally
        {
            WriteLock.Release();
        }
    }

    public async Task<bool> TryResetLayoutAsync(string? expectedRevision)
    {
        await WriteLock.WaitAsync();
        try
        {
            if (expectedRevision is not null && ComputeRevision(await ReadStoredJsonAsync()) != expectedRevision)
            {
                return false;
            }

            await ResetLayoutCoreAsync();
            return true;
        }
        finally
        {
            WriteLock.Release();
        }
    }

    public async Task<HomepageLayoutConfig> GetLayoutAsync() => ParseLayout(await ReadStoredJsonAsync());

    public async Task SaveLayoutAsync(HomepageLayoutConfig layout)
    {
        await WriteLock.WaitAsync();
        try
        {
            await SaveLayoutCoreAsync(layout);
        }
        finally
        {
            WriteLock.Release();
        }
    }

    private async Task SaveLayoutCoreAsync(HomepageLayoutConfig layout)
    {
        layout = HomepageWidgetCatalog.Normalize(layout);

        using var scope = scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await unitOfWork.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();
        var json = JsonSerializer.Serialize(layout, JsonOptions);

        if (setting == null)
        {
            setting = new Setting
            {
                Name = SettingName,
                DataType = Setting.DataTypeEnum.String,
                StringSetting = json
            };
            unitOfWork.Settings.Add(setting);
        }
        else
        {
            setting.DataType = Setting.DataTypeEnum.String;
            setting.StringSetting = json;
            unitOfWork.Settings.Update(setting);
        }

        await unitOfWork.SaveChangesAsync();
    }

    public async Task ResetLayoutAsync()
    {
        await WriteLock.WaitAsync();
        try
        {
            await ResetLayoutCoreAsync();
        }
        finally
        {
            WriteLock.Release();
        }
    }

    private async Task ResetLayoutCoreAsync()
    {
        using var scope = scopeFactory.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var setting = (await unitOfWork.Settings.GetAsync(x => x.Name == SettingName)).FirstOrDefault();

        if (setting == null)
        {
            return;
        }

        unitOfWork.Settings.Remove(setting);
        await unitOfWork.SaveChangesAsync();
    }
}