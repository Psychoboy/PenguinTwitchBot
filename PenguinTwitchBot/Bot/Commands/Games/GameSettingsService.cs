using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Core;
using PenguinTwitchBot.Database.Bot.Models.Games;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Repository;
using Microsoft.Extensions.Caching.Memory;

namespace PenguinTwitchBot.Bot.Commands.Games
{
    public class GameSettingsService(
        ILogger<GameSettingsService> logger,
        IServiceScopeFactory scopeFactory,
        IMemoryCache cache
        ) : IGameSettingsService
    {
        private static string NormalizeKey(string value)
        {
            return UsernameNormalizer.Normalize(value);
        }

        private static string NormalizeGameName(string gameName)
        {
            return NormalizeKey(gameName);
        }

        private static string NormalizeSettingName(string settingName)
        {
            return NormalizeKey(settingName);
        }

        private static string BuildSettingCacheKey(string gameName, string settingName)
        {
            return $"{NormalizeGameName(gameName)}-{NormalizeSettingName(settingName)}";
        }

        private static string BuildPointTypeCacheKey(string gameName)
        {
            return $"{NormalizeGameName(gameName)}-PointType";
        }

        //Default Parameter names
        /// <summary>
        /// Used to replace the PointType in a string with the actual PointType name.
        /// </summary>
        public static readonly string POINT_TYPE = "{PointType}";
        /// <summary>
        /// Used to replace the points value with the actual points value
        /// </summary>
        public static readonly string POINTS = "{Points}";
        /// <summary>
        /// used to replace the points name with actual points name
        /// </summary>
        public static readonly string POINTS_NAME = "{PointsName}";
        /// <summary>
        /// Used to replace the cost value with the actual cost value
        /// </summary>
        public static readonly string COST = "{Cost}";
        /// <summary>
        /// Used to replace the the name witht he actual users name
        /// </summary>
        public static readonly string NAME = "{Name}";
        /// <summary>
        /// used to replace the command name with the actual command name
        /// </summary>
        public static readonly string COMMAND_NAME = "{CommandName}";
        /// <summary>
        /// used to replace the command name with the actual command name
        /// </summary>
        public static readonly string COMMAND = "{Command}";
        /// <summary>
        /// Used for the minimum bet
        /// </summary>
        public static readonly string MinBet = "{MinBet}";
        /// <summary>
        /// Used for the maximum bet
        /// </summary>
        public static readonly string MaxBet = "{MaxBet}";
        /// <summary>
        /// Used for the amount
        /// </summary>
        public static readonly string Amount = "{Amount}";

        private static readonly string PointTypeId = NormalizeSettingName("PointTypeId");


        public async Task<string> GetStringSetting(string gameName, string settingName, string defaultValue)
        {
            var setting = await GetSetting(gameName, settingName);
            if (setting != null)
            {
                if (setting.SettingStringValue != null)
                {
                    return setting.SettingStringValue;
                }
            }
            return defaultValue;
        }
        public async Task<List<string>> GetStringListSetting(string gameName, string settingName, List<string> defaultValue)
        {
            var setting = await GetSetting(gameName, settingName);
            if (setting != null)
            {
                if (setting.SettingStringValue != null)
                {
                    return [.. setting.SettingStringValue.Split(',').Select(x => x.Trim())];
                }
            }
            return defaultValue;
        }

        public async Task<int> GetIntSetting(string gameName, string settingName, int defaultValue)
        {
            var setting = await GetSetting(gameName, settingName);
            if (setting != null)
            {
                return setting.SettingIntValue;
            }
            return defaultValue;
        }

        public async Task<bool> GetBoolSetting(string gameName, string settingName, bool defaultValue)
        {
            var setting = await GetSetting(gameName, settingName);
            if (setting != null)
            {
                return setting.SettingBoolValue;
            }
            return defaultValue;
        }

        public async Task<double> GetDoubleSetting(string gameName, string settingName, double defaultValue)
        {
            var setting = await GetSetting(gameName, settingName);
            if (setting != null)
            {
                return setting.SettingDoubleValue;
            }
            return defaultValue;
        }

        public async Task<long> GetLongSetting(string gameName, string settingName, long defaultValue)
        {
            var setting = await GetSetting(gameName, settingName);
            if (setting != null)
            {
                return setting.SettingLongValue;
            }
            return defaultValue;
        }

        public async Task SetStringSetting(string gameName, string settingName, string value)
        {
            var setting = await GetSetting(gameName, settingName);
            setting ??= new GameSetting
            {
                GameName = gameName,
                SettingName = settingName,
                SettingStringValue = value
            };
            setting.SettingStringValue = value;
            await SaveSetting(setting);
        }

        public async Task SetIntSetting(string gameName, string settingName, int value)
        {
            var setting = await GetSetting(gameName, settingName);
            setting ??= new GameSetting
            {
                GameName = gameName,
                SettingName = settingName,
                SettingIntValue = value
            };
            setting.SettingIntValue = value;
            await SaveSetting(setting);
        }

        public async Task SetBoolSetting(string gameName, string settingName, bool value)
        {
            var setting = await GetSetting(gameName, settingName);
            setting ??= new GameSetting
            {
                GameName = gameName,
                SettingName = settingName,
                SettingBoolValue = value
            };
            setting.SettingBoolValue = value;
            await SaveSetting(setting);
        }

        public async Task SetDoubleSetting(string gameName, string settingName, double value)
        {
            var setting = await GetSetting(gameName, settingName);
            setting ??= new GameSetting
            {
                GameName = gameName,
                SettingName = settingName,
                SettingDoubleValue = value
            };
            setting.SettingDoubleValue = value;
            await SaveSetting(setting);
        }

        public async Task SetLongSetting(string gameName, string settingName, long value)
        {
            var setting = await GetSetting(gameName, settingName);
            setting ??= new GameSetting
            {
                GameName = gameName,
                SettingName = settingName,
                SettingLongValue = value
            };
            setting.SettingLongValue = value;
            await SaveSetting(setting);
        }

        public Task SaveSetting(string gameName, string settingName, string value)
        {
            return SetStringSetting(gameName, settingName, value);
        }

        public Task SaveSetting(string gameName, string settingName, int value)
        {
            return SetIntSetting(gameName, settingName, value);
        }

        public Task SaveSetting(string gameName, string settingName, double value)
        {
            return SetDoubleSetting(gameName, settingName, value);
        }

        public Task SaveSetting(string gameName, string settingName, bool value)
        {
            return SetBoolSetting(gameName, settingName, value);
        }

        public Task SaveSetting(string gameName, string settingName, long value)
        {
            return SetLongSetting(gameName, settingName, value);
        }

        private async Task<GameSetting?> GetSetting(string gameName, string settingName)
        {
            var normalizedGameName = NormalizeGameName(gameName);
            var normalizedSettingName = NormalizeSettingName(settingName);
            var cacheKey = BuildSettingCacheKey(normalizedGameName, normalizedSettingName);

            if(cache.TryGetValue(cacheKey, out GameSetting? setting) && setting != null)
            {
                return setting;
            }

            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            setting = (await dbContext.GameSettings.GetAsync(x =>
                x.GameName == normalizedGameName &&
                x.SettingName == normalizedSettingName,
                orderBy: q => q.OrderByDescending(x => x.Id),
                limit: 1)).FirstOrDefault();

            if (setting != null)
            {
                cache.Set(cacheKey, setting);
            }
            else
            {
                cache.Remove(cacheKey);
            }

            return setting;
        }

        private async Task SaveSetting(GameSetting setting)
        {
            setting.GameName = NormalizeGameName(setting.GameName);
            setting.SettingName = NormalizeSettingName(setting.SettingName);

            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            dbContext.GameSettings.Update(setting);
            await dbContext.SaveChangesAsync();
            var cacheKey = BuildSettingCacheKey(setting.GameName, setting.SettingName);
            cache.Set(cacheKey, setting);
        }

        private PointType? GetCachedPointTypeForGame(string gameName)
        {
            if (cache.TryGetValue(BuildPointTypeCacheKey(gameName), out PointType? pointType))
            {
                return pointType;
            }
            return null;
        }

        public async Task<PointType> GetDefaultPointType()
        {
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await GetDefaultPointType(dbContext) ?? PointsSystem.GetDefaultPointType();
        }

        private static async Task<PointType?> GetDefaultPointType(IUnitOfWork dbContext)
        {
            var pointTypes = await dbContext.PointTypes.GetAllAsync();
            return SelectDefaultPointType(pointTypes);
        }

        private static PointType? SelectDefaultPointType(IEnumerable<PointType> pointTypes) => pointTypes
                .OrderBy(pointType => pointType.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(pointType => pointType.Id)
                .FirstOrDefault();

        public async Task<PointType> GetPointTypeForGame(string gameName)
        {
            gameName = NormalizeGameName(gameName);
            var pointType = GetCachedPointTypeForGame(gameName);
            if (pointType != null)
            {
                return pointType;
            }
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var setting = (await dbContext.GameSettings.GetAsync(x =>
                x.GameName == gameName &&
                x.SettingName == PointTypeId)).FirstOrDefault();
            if(setting != null)
            {
                if (Guid.TryParse(setting.SettingStringValue, out var ptGuid))
                {
                    pointType = await dbContext.PointTypes.GetByIdAsync(ptGuid);
                }
                else
                {
                    pointType = await GetDefaultPointType(dbContext);
                }

                if(pointType != null)
                    return pointType;
                else
                {
                    return PointsSystem.GetDefaultPointType();
                }
            }
            logger.LogWarning("PointType not found for game {gameName}, using default.", gameName);
            var defaultPointType = await GetDefaultPointType(dbContext);
            if (defaultPointType != null)
            {
                await SetPointTypeForGame(gameName, defaultPointType.Id);
                return defaultPointType;
            }
            return PointsSystem.GetDefaultPointType();
        }

        public async Task<List<PointGamePair>> GetAllPointTypes()
        {
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var settings = await dbContext.GameSettings.Find(x => x.SettingName.Equals(PointTypeId)).ToListAsync();
            var allPointTypes = await dbContext.PointTypes.GetAllAsync();
            var defaultPointType = SelectDefaultPointType(allPointTypes) ?? PointsSystem.GetDefaultPointType();
            List<PointGamePair> result = [];
            foreach (var setting in settings)
            {
                PointType? pointType = null;
                if (Guid.TryParse(setting.SettingStringValue, out var ptId))
                {
                    pointType = allPointTypes.FirstOrDefault(p => p.Id == ptId);
                }
                if(pointType == null)
                {
                    await RegisterDefaultPointForGame(setting.GameName);
                    result.Add(new PointGamePair
                    {
                        Setting = setting,
                        PointType = defaultPointType
                    });
                } else
                {
                    result.Add(new PointGamePair { Setting = setting, PointType = pointType });
                }
            }
            result.Sort((a, b) => a.Setting.GameName.CompareTo(b.Setting.GameName));
            return result;
        }

        public async Task RegisterDefaultPointForGame(string gameName)
        {
            gameName = NormalizeGameName(gameName);
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var setting = (await dbContext.GameSettings.GetAsync(x =>
                x.GameName == gameName &&
                x.SettingName == PointTypeId)).FirstOrDefault();
            if (setting == null)
            {
                var defaultPointType = await GetDefaultPointType(dbContext);
                if (defaultPointType != null)
                {
                    await SetPointTypeForGame(gameName, defaultPointType.Id);
                }
            }
        }

        public async Task SetPointTypeForGame(string gameName, Guid pointTypeId)
        {
            gameName = NormalizeGameName(gameName);
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var setting = (await dbContext.GameSettings.GetAsync(x =>
                x.GameName == gameName &&
                x.SettingName == PointTypeId)).FirstOrDefault();
            if (setting != null)
            {
                setting.SettingStringValue = pointTypeId.ToString();
            }
            else
            {
                setting = new GameSetting
                {
                    GameName = gameName,
                    SettingName = "PointTypeId",
                    SettingStringValue = pointTypeId.ToString()
                };
            }
            dbContext.GameSettings.Update(setting);
            await dbContext.SaveChangesAsync();
            var pointTypeCacheKey = BuildPointTypeCacheKey(gameName);
            cache.Remove(pointTypeCacheKey);
            cache.Set(pointTypeCacheKey, await GetPointTypeForGame(gameName));
        }
    }
}
