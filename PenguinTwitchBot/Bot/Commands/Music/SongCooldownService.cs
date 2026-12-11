using Google.Apis.YouTube.v3;
using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Repository;
using PenguinTwitchBot.Helpers;

namespace PenguinTwitchBot.Bot.Commands.Music
{
    public partial class SongCooldownService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<SongCooldownService> logger) : ISongCooldownService
    {
        private const string DefaultCooldownMessage = "Song '{0}' is on cooldown for another {1}.";
        private const string SettingEnabled = "SongCooldown.Enabled";
        private const string SettingMinutes = "SongCooldown.Minutes";
        private const string SettingMessageEnabled = "SongCooldown.MessageEnabled";
        private const string SettingMessage = "SongCooldown.Message";
        private const string SettingExemptSkippedVetoed = "SongCooldown.ExemptSkippedVetoed";

        public async Task<SongCooldownSettings> GetSettingsAsync()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            string[] names = [SettingEnabled, SettingMinutes, SettingMessageEnabled, SettingMessage, SettingExemptSkippedVetoed];
            var rows = (await unitOfWork.Settings.GetAsync(x => names.Contains(x.Name)))
                .GroupBy(x => x.Name)
                .ToDictionary(g => g.Key, g => g.First());
            Setting? Row(string name) => rows.GetValueOrDefault(name);

            var enabled = Row(SettingEnabled)?.IntSetting == 1;
            var minutes = Row(SettingMinutes)?.IntSetting ?? 60;
            var msgEnabled = Row(SettingMessageEnabled)?.IntSetting == 1;
            var msg = Row(SettingMessage)?.StringSetting;
            var exempt = Row(SettingExemptSkippedVetoed)?.IntSetting == 1;

            if (string.IsNullOrWhiteSpace(msg))
            {
                msg = DefaultCooldownMessage;
            }

            return new SongCooldownSettings
            {
                Enabled = enabled,
                CooldownMinutes = minutes > 0 ? minutes : 60,
                MessageEnabled = msgEnabled,
                Message = msg,
                ExemptSkippedVetoed = exempt
            };
        }

        public async Task SaveSettingsAsync(SongCooldownSettings settings)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await SaveIntSetting(unitOfWork, SettingEnabled, settings.Enabled ? 1 : 0);
            await SaveIntSetting(unitOfWork, SettingMinutes, settings.CooldownMinutes);
            await SaveIntSetting(unitOfWork, SettingMessageEnabled, settings.MessageEnabled ? 1 : 0);
            if (!IsValidCooldownMessageTemplate(settings.Message))
            {
                settings.Message = DefaultCooldownMessage;
            }
            await SaveStringSetting(unitOfWork, SettingMessage, settings.Message);
            await SaveIntSetting(unitOfWork, SettingExemptSkippedVetoed, settings.ExemptSkippedVetoed ? 1 : 0);

            await unitOfWork.SaveChangesAsync();
        }

        internal static bool IsValidCooldownMessageTemplate(string? template)
        {
            if (string.IsNullOrWhiteSpace(template)) return false;

            var i = 0;
            while (i < template.Length)
            {
                var c = template[i];
                if (c == '}')
                {
                    if (i + 1 < template.Length && template[i + 1] == '}') { i += 2; continue; }
                    return false;
                }
                if (c != '{') { i++; continue; }
                if (i + 1 < template.Length && template[i + 1] == '{') { i += 2; continue; }

                i++;
                var indexStart = i;
                while (i < template.Length && char.IsAsciiDigit(template[i])) i++;
                if (i == indexStart || i - indexStart > 1 || template[indexStart] > '1') return false;
                while (i < template.Length && template[i] == ' ') i++;
                if (i < template.Length && template[i] == ',')
                {
                    i++;
                    while (i < template.Length && template[i] == ' ') i++;
                    if (i < template.Length && template[i] == '-') i++;
                    var alignStart = i;
                    while (i < template.Length && char.IsAsciiDigit(template[i])) i++;
                    if (i == alignStart || i - alignStart > 4) return false;
                    while (i < template.Length && template[i] == ' ') i++;
                }
                if (i < template.Length && template[i] == ':')
                {
                    i++;
                    while (i < template.Length && template[i] != '}')
                    {
                        if (template[i] == '{') return false;
                        i++;
                    }
                }
                if (i >= template.Length || template[i] != '}') return false;
                i++;
            }

            return true;
        }

        private static async Task SaveIntSetting(IUnitOfWork unitOfWork, string name, int value)
        {
            var existing = (await unitOfWork.Settings.GetAsync(x => x.Name == name)).FirstOrDefault();
            if (existing == null)
            {
                await unitOfWork.Settings.AddAsync(new Setting { Name = name, DataType = Setting.DataTypeEnum.Int, IntSetting = value });
            }
            else
            {
                existing.DataType = Setting.DataTypeEnum.Int;
                existing.IntSetting = value;
                unitOfWork.Settings.Update(existing);
            }
        }

        private static async Task SaveStringSetting(IUnitOfWork unitOfWork, string name, string value)
        {
            var existing = (await unitOfWork.Settings.GetAsync(x => x.Name == name)).FirstOrDefault();
            if (existing == null)
            {
                await unitOfWork.Settings.AddAsync(new Setting { Name = name, DataType = Setting.DataTypeEnum.String, StringSetting = value });
            }
            else
            {
                existing.DataType = Setting.DataTypeEnum.String;
                existing.StringSetting = value;
                unitOfWork.Settings.Update(existing);
            }
        }

        public async Task<SongCooldown?> GetActiveCooldownAsync(string songIdOrUrl)
        {
            var songId = YouTubeUrlHelper.ExtractVideoId(songIdOrUrl) ?? songIdOrUrl;
            if (string.IsNullOrWhiteSpace(songId)) return null;

            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await unitOfWork.SongCooldowns.GetBySongIdAsync(songId);
        }

        public async Task<List<SongCooldown>> GetActiveCooldownsAsync()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await unitOfWork.SongCooldowns.GetActiveCooldownsAsync();
        }

        public async Task<SongCooldown?> AddCooldownAsync(string songIdOrUrl, string? title, TimeSpan duration, string addedBy = "System")
        {
            var songId = YouTubeUrlHelper.ExtractVideoId(songIdOrUrl) ?? songIdOrUrl;
            if (string.IsNullOrWhiteSpace(songId)) return null;

            if (string.IsNullOrWhiteSpace(title) || title.Equals(songId, StringComparison.Ordinal))
            {
                title = await ResolveSongTitleAsync(songId) ?? songId;
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await unitOfWork.SongCooldowns.RemoveBySongIdAsync(songId);

            var expiresAt = DateTime.UtcNow.Add(duration);
            var cooldown = new SongCooldown
            {
                SongId = songId,
                Title = title,
                CooldownExpiresAt = expiresAt,
                AddedBy = addedBy,
                AddedAt = DateTime.UtcNow
            };

            await unitOfWork.SongCooldowns.AddAsync(cooldown);
            try
            {
                await unitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                logger.LogInformation(ex, "Song cooldown admission lost a concurrent race for {SongId}", LogSanitizer.Clean(songId));
                return null;
            }
            logger.LogInformation("Added song cooldown for {SongId} ('{Title}') expiring at {ExpiresAt} by {AddedBy}", LogSanitizer.Clean(songId), LogSanitizer.Clean(cooldown.Title), expiresAt, LogSanitizer.Clean(addedBy));
            return cooldown;
        }

        private async Task<string?> ResolveSongTitleAsync(string songId)
        {
            try
            {
                var apiKey = configuration["youtubeApi"];
                if (string.IsNullOrWhiteSpace(apiKey)) return null;

                using var youtubeService = new YouTubeService(new Google.Apis.Services.BaseClientService.Initializer
                {
                    ApiKey = apiKey,
                    ApplicationName = GetType().ToString()
                });

                var request = youtubeService.Videos.List("snippet");
                request.Id = songId;
                var response = await request.ExecuteAsync();
                var item = response?.Items?.FirstOrDefault();
                return item?.Snippet?.Title;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to resolve YouTube video title for {SongId}", LogSanitizer.Clean(songId));
                return null;
            }
        }

        public async Task<bool> ClearCooldownAsync(string songIdOrUrl)
        {
            var songId = YouTubeUrlHelper.ExtractVideoId(songIdOrUrl) ?? songIdOrUrl;
            if (string.IsNullOrWhiteSpace(songId)) return false;

            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await unitOfWork.SongCooldowns.RemoveBySongIdAsync(songId);
            await unitOfWork.SaveChangesAsync();
            logger.LogInformation("Cleared song cooldown for {SongId}", LogSanitizer.Clean(songId));
            return true;
        }

        public async Task ClearAllCooldownsAsync()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await unitOfWork.SongCooldowns.ClearAllAsync();
            await unitOfWork.SaveChangesAsync();
            logger.LogInformation("Cleared all song cooldowns.");
        }
    }
}
