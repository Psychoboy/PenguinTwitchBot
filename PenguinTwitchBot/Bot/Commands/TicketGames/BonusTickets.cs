using PenguinTwitchBot.Application.ChatMessage.Notification;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using Microsoft.Extensions.Hosting;
using System.Security.Cryptography;

namespace PenguinTwitchBot.Bot.Commands.TicketGames
{
    public class BonusTickets(
        IPointsSystem pointSystem,
        IGameSettingsService gameSettingsService,
        Application.Notifications.IPenguinDispatcher dispatcher, 
        IServiceBackbone serviceBackbone, 
        IViewerFeature viewerFeature,
        ILogger<BonusTickets> logger) : IBonusTickets, IHostedService
    {
        public static readonly string GAMENAME = "Bonus";
        public static readonly string MINAMOUNT = "MinAmount";
        public static readonly string MAXAMOUNT = "MaxAmount";
        public static readonly string ANNOUNCEINCHAT = "AnnounceInChat";
        public static readonly string WINMESSAGE = "WinMessage";
        public static readonly string ERRORMESSAGE = "ErrorMessage";

        private static readonly HashSet<string> ClaimedBonuses = new(StringComparer.OrdinalIgnoreCase);
        private static readonly SemaphoreSlim _semaphoreSlim = new(1);
        public async Task<bool> DidUserRedeemBonus(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            await _semaphoreSlim.WaitAsync();
            try
            {
                return ClaimedBonuses.Contains(userId);
            }
            finally
            {
                _semaphoreSlim.Release();
            }
        }

        public async Task<bool> RedeemBonus(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            await _semaphoreSlim.WaitAsync();
            try
            {
                var viewer = await viewerFeature.GetViewerByUserId(userId);
                if (viewer == null)
                {
                    logger.LogWarning("Could not find viewer {userId} when trying to redeem bonus points.", userId);
                    return false;
                }

                var displayName = string.IsNullOrWhiteSpace(viewer.DisplayName) ? viewer.Username : viewer.DisplayName;

                if (ClaimedBonuses.Contains(userId))
                {
                    logger.LogWarning("{displayName} ({userId}) tried to claim bonus points twice.", displayName, userId);
                    return false;
                }
                if (serviceBackbone.IsOnline == false)
                {
                    logger.LogWarning("{displayName} ({userId}) tried to claim bonus points while stream offline.", displayName, userId);
                    return false;
                }
                ClaimedBonuses.Add(userId);
                var pointType = await gameSettingsService.GetPointTypeForGame(GAMENAME);
                var pointsName = string.IsNullOrWhiteSpace(pointType.Name) ? "points" : pointType.Name;
                var minAmount = Math.Clamp(await gameSettingsService.GetIntSetting(GAMENAME, MINAMOUNT, 25), 1, int.MaxValue - 1);
                var maxAmount = Math.Clamp(await gameSettingsService.GetIntSetting(GAMENAME, MAXAMOUNT, 50), minAmount, int.MaxValue - 1);
                var ticketsWon = RandomNumberGenerator.GetInt32(minAmount, maxAmount + 1);
                var amount = await pointSystem.AddPointsByUserIdAndGame(userId, GAMENAME, ticketsWon);
                if (amount == 0)
                {
                    logger.LogWarning("Failed to add {ticketsWon} bonus points to {displayName} ({userId}).", ticketsWon, displayName, userId);
                    var errorMsg = (await gameSettingsService.GetStringSetting(GAMENAME, ERRORMESSAGE, "{Name}, something went wrong when trying to give you bonus {PointsName}. Please contact a moderator.")) ?? string.Empty;
                    errorMsg = errorMsg
                        .Replace("{Name}", displayName, StringComparison.OrdinalIgnoreCase)
                        .Replace(GameSettingsService.POINTS_NAME, pointsName, StringComparison.OrdinalIgnoreCase);
                    await dispatcher.Publish(new SendBotMessage(errorMsg, true));
                    return false;
                }
                logger.LogInformation("Gave {displayName} ({userId}) {points} {pointType} via website.", displayName, userId, ticketsWon, pointsName);
                var announceInChat = await gameSettingsService.GetBoolSetting(GAMENAME, ANNOUNCEINCHAT, true);
                if (announceInChat)
                {
                    var winMessage = (await gameSettingsService.GetStringSetting(GAMENAME, WINMESSAGE, "{Name} just got {Amount} bonus {PointsName} from the bot interface and now has {Total} {PointsName}.")) ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(winMessage))
                    {
                        winMessage = winMessage
                            .Replace("{Name}", displayName, StringComparison.OrdinalIgnoreCase)
                            .Replace("{Amount}", ticketsWon.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                            .Replace(GameSettingsService.POINTS_NAME, pointsName, StringComparison.OrdinalIgnoreCase)
                            .Replace("{Total}", amount.ToString("N0"), StringComparison.OrdinalIgnoreCase);
                        await dispatcher.Publish(new SendBotMessage(winMessage, true));
                    }
                }
                return true;
            }
            finally
            {
                _semaphoreSlim.Release();
            }
        }

        public async Task Reset()
        {
            await _semaphoreSlim.WaitAsync();
            try
            {
                ClaimedBonuses.Clear();
            }
            finally
            {
                _semaphoreSlim.Release();
            }
        }

        private Task Setup()
        {
            return pointSystem.RegisterDefaultPointForGame(GAMENAME);
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            await Setup();
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            await Reset();
        }
    }
}
