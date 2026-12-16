using PenguinTwitchBot.Services;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Bot.Models;
using System.Globalization;
using PenguinTwitchBot.Models;
using PenguinTwitchBot.Database.Repository;
using LinqToDB.Internal.SqlQuery;
using System.Collections.Concurrent;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Services;
using Microsoft.EntityFrameworkCore;

namespace PenguinTwitchBot.Bot.Core.Points
{
    public class PointsSystem(
        IViewerFeature viewerFeature,
        ILogger<PointsSystem> logger,
        IServiceScopeFactory scopeFactory,
        IGameSettingsService gameSettingsService,
        IServiceBackbone serviceBackbone,
        Application.Notifications.IPenguinDispatcher dispatcher,
        ICommandHandler commandHandler,
        IChatNoiseSettingsService? chatNoiseSettings = null,
        IDisplayNameResolver? displayNameResolver = null
        ) : BaseCommandService(serviceBackbone, commandHandler, "PointsSystem", dispatcher), IPointsSystem, IHostedService
    {
        public static bool IncludeSubsInActive = true;
        private static readonly KeyedSemaphore UserLocks = new();
        private static readonly Prometheus.Gauge NumberOfPoints = Prometheus.Metrics.CreateGauge("points", "Number of points", ["username", "pointTypeId"]);
        private static readonly Prometheus.Gauge NumberOfPointsByGame = Prometheus.Metrics.CreateGauge("points_by_game", "Number of points by game", ["game", "pointTypeId"]);
        public event Action<string>? PointsChanged;

        private void NotifyPointsChanged(string userId)
        {
            try
            {
                PointsChanged?.Invoke(userId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error notifying points change for {userId}", userId);
            }
        }

        public async Task<long> AddPointsByUserId(string userId, Guid pointType, long points)
        {
            using var userLock = await UserLocks.AcquireAsync($"{userId}:{pointType}", CancellationToken.None);
            try
            {
                var viewer = await viewerFeature.GetViewerByUserId(userId);
                if (viewer == null)
                {
                    logger.LogWarning("Viewer not found for user {userId}", userId);
                    return 0;
                }

                if(points < 0)
                {
                    logger.LogWarning("Attempted to add negative points for user {userId}", userId);
                    return 0;
                }

                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var userPoints = await db.UserPoints.GetUserPointsByUserId(userId, pointType);
                if (userPoints == null)
                {
                    userPoints = new UserPoints
                    {
                        UserId = userId,
                        Username = viewer.Username,
                        PointTypeId = pointType,
                        Points = points
                    };
                    await db.UserPoints.AddAsync(userPoints);
                }
                else
                {
                    if(!userPoints.Username.Equals(viewer.Username, StringComparison.OrdinalIgnoreCase))
                    {
                        userPoints.Username = viewer.Username;
                    }
                    userPoints.Points += points;
                    db.UserPoints.Update(userPoints);
                }
                try
                {
                    NumberOfPoints.WithLabels(userPoints.Username, pointType.ToString()).Inc(points);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error updating metric");
                }
                await db.SaveChangesAsync();
                NotifyPointsChanged(userId);
                return userPoints.Points;
            }
            catch(Exception ex)
            {
                logger.LogError(ex, "Error adding points to user {userId}", userId);
                return 0;
            }
        }

        public async Task<bool> AddPointsByUserIdOnce(string userId, Guid pointType, long points, string operationId)
        {
            if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A user ID is required.", nameof(userId));
            if (pointType == Guid.Empty) throw new ArgumentOutOfRangeException(nameof(pointType));
            if (points <= 0) throw new ArgumentOutOfRangeException(nameof(points), "An idempotent point award must be positive.");
            if (string.IsNullOrWhiteSpace(operationId) || operationId.Length > 180)
                throw new ArgumentException("The point award operation ID must contain 1-180 characters.", nameof(operationId));

            using var userLock = await UserLocks.AcquireAsync($"{userId}:{pointType}", CancellationToken.None);
            var settingName = $"points_award_once:{operationId}";

            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var marker = (await db.Settings.GetAsync(x => x.Name == settingName)).FirstOrDefault();
            var userPoints = await db.UserPoints.GetUserPointsByUserId(userId, pointType);
            if (marker != null)
            {
                var expectedMarkerValue = $"{userId}:{pointType}:{points}";
                if (!string.Equals(marker.StringSetting, expectedMarkerValue, StringComparison.Ordinal))
                    throw new InvalidOperationException("The point award operation ID was already used with different payout details.");
                return true;
            }

            var viewer = await viewerFeature.GetViewerByUserId(userId)
                ?? throw new InvalidOperationException($"Viewer {userId} was not found for an idempotent point award.");

            if (userPoints == null)
            {
                userPoints = new UserPoints
                {
                    UserId = userId,
                    Username = viewer.Username,
                    PointTypeId = pointType,
                    Points = points
                };
                await db.UserPoints.AddAsync(userPoints);
            }
            else
            {
                userPoints.Username = viewer.Username;
                userPoints.Points = checked(userPoints.Points + points);
                db.UserPoints.Update(userPoints);
            }

            await db.Settings.AddAsync(new Setting
            {
                Name = settingName,
                DataType = Setting.DataTypeEnum.String,
                StringSetting = $"{userId}:{pointType}:{points.ToString(CultureInfo.InvariantCulture)}"
            });
            await db.SaveChangesAsync();
            NotifyPointsChanged(userId);
            try
            {
                NumberOfPoints.WithLabels(userPoints.Username, pointType.ToString()).Inc(points);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating points metric for idempotent award {OperationId}", operationId);
            }

            return true;
        }

        public async Task<long> SetPointsByUserId(string userId, Guid pointType, long points)
        {
            if (points < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(points), "Point balances cannot be negative.");
            }

            using var userLock = await UserLocks.AcquireAsync($"{userId}:{pointType}", CancellationToken.None);
            var viewer = await viewerFeature.GetViewerByUserId(userId);
            if (viewer == null)
            {
                logger.LogWarning("Viewer not found for user {userId}", userId);
                return 0;
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var userPoints = await db.UserPoints.GetUserPointsByUserId(userId, pointType);
            var previousPoints = userPoints?.Points ?? 0;
            if (userPoints == null)
            {
                userPoints = new UserPoints
                {
                    UserId = userId,
                    Username = viewer.Username,
                    PointTypeId = pointType,
                    Points = points
                };
                await db.UserPoints.AddAsync(userPoints);
            }
            else
            {
                userPoints.Username = viewer.Username;
                userPoints.Points = points;
                db.UserPoints.Update(userPoints);
            }

            await db.SaveChangesAsync();
            NotifyPointsChanged(userId);
            try
            {
                var delta = points - previousPoints;
                if (delta > 0)
                    NumberOfPoints.WithLabels(userPoints.Username, pointType.ToString()).Inc(delta);
                else if (delta < 0)
                    NumberOfPoints.WithLabels(userPoints.Username, pointType.ToString()).Dec(-delta);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating metrics for set points");
            }

            return points;
        }

        public async Task<long> AddPointsByUsername(string username, Guid pointType, long points)
        {
            var viewer = await viewerFeature.GetViewerByUserName(username);
            if (viewer == null)
            {
                logger.LogWarning("Viewer not found for username {username}", username.Replace(Environment.NewLine, "").Replace("\n", "").Replace("\r", ""));
                return 0;
            }
            return await AddPointsByUserId(viewer.UserId, pointType, points);
        }

        //public Task<long> GetMaxPointsByUserId(string userId, int pointType)
        //{
        //    throw new NotImplementedException();
        //}

        public async Task<long> GetMaxPointsByUserId(string userId, Guid pointType, long max)
        {
            var viewerPoints = await GetUserPointsByUserId(userId, pointType);
            if (viewerPoints == null)
            {
                return 0;
            }
            if(viewerPoints.Points > max)
            {
                return max;
            }
            return viewerPoints.Points;
        }

        public async Task<UserPoints> GetUserPointsByUserId(string userId, Guid pointType)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var userPoints = await db.UserPoints.GetUserPointsByUserId(userId, pointType);
            var viewer = await viewerFeature.GetViewerByUserId(userId);
            if (viewer == null)
            {
                logger.LogWarning("Viewer not found for user {userId}", userId);
                return new();
            }
            if (userPoints == null)
            {
                userPoints = new UserPoints
                {
                    UserId = userId,
                    Username = viewer.Username,
                    PointTypeId = pointType
                };
                await db.UserPoints.AddAsync(userPoints);
                await db.SaveChangesAsync();
            }
            return userPoints;
        }

        public async Task<UserPoints> GetUserPointsByUsername(string username, Guid pointType)
        {
            var viewer = await viewerFeature.GetViewerByUserName(username);
            if (viewer == null)
            {
                logger.LogWarning("Viewer not found for username {username}", username);
                return new();
            }
            return await GetUserPointsByUserId(viewer.UserId, pointType);
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            await CreateInitialDataIfNeeded();
            await Register();
            ServiceBackbone.StreamStarted += StreamStarted;
            logger.LogInformation("Started {module}", nameof(PointsSystem));
        }

        private async Task CreateInitialDataIfNeeded()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var pointTypes = await db.PointTypes.GetAllAsync();
            if (!pointTypes.Any())
            {
                await db.PointTypes.AddAsync(GetDefaultPointType());
                await db.SaveChangesAsync();
                logger.LogInformation("Initial data created");
            }
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopped {module}", nameof(PointsSystem));
            ServiceBackbone.StreamStarted -= StreamStarted;
            return Task.CompletedTask;
        }

        public async Task<PointType?> GetPointTypeById(Guid pointTypeId)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.PointTypes.GetByIdAsync(pointTypeId);

        }

        public async Task<PointType?> GetPointTypeByName(string name)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
#pragma warning disable RCS1155 // Use StringComparison when comparing strings
#pragma warning disable CA1862 // Use the 'StringComparison' method overloads to perform case-insensitive string comparisons
            return (await db.PointTypes.GetAsync(x => x.Name.ToLower() == name.ToLower())).FirstOrDefault();
#pragma warning restore CA1862 // Use the 'StringComparison' method overloads to perform case-insensitive string comparisons
#pragma warning restore RCS1155 // Use StringComparison when comparing strings
        }

        public async Task<IEnumerable<PointType>> GetPointTypes()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.PointTypes.GetAsync(includeProperties: "PointCommands");
        }

        public async Task AddPointType(PointType pointType)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await db.PointTypes.AddAsync(pointType);
            await db.SaveChangesAsync();
        }

        public async Task UpdatePointType(PointType pointType)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.PointTypes.Update(pointType);
            await db.SaveChangesAsync();
        }

        public async Task DeletePointType(Guid pointTypeId)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var pointType = await db.PointTypes.GetByIdAsync(pointTypeId);
            if (pointType != null)
            {
                db.PointTypes.Remove(pointType);
                await db.SaveChangesAsync();
            }
        }

        public static PointType GetDefaultPointType()
        {

            var defaultPoint = new PointType
            {
                Id = Guid.CreateVersion7(),
                Name = "Points",
                Description = "Points earned by viewers",
            };

            defaultPoint.PointCommands.Add(new PointCommand
            {
                CommandName = "addpoints",
                Description = "Add points to a user",
                MinimumRank = Rank.Streamer,
                SayCooldown = false,
                Category = "Points",
                CommandType = PointCommandType.Add
            });

            defaultPoint.PointCommands.Add(new PointCommand
            {
                CommandName = "removepoints",
                Description = "Remove points from a user",
                MinimumRank = Rank.Streamer,
                SayCooldown = false,
                Category = "Points",
                CommandType = PointCommandType.Remove
            });

            defaultPoint.PointCommands.Add(new PointCommand
            {
                CommandName = "getpoints",
                Description = "Get points for a user",
                MinimumRank = Rank.Viewer,
                SayCooldown = false,
                Category = "Points",
                CommandType = PointCommandType.Get
            });

            defaultPoint.PointCommands.Add(new PointCommand
            {
                CommandName = "setpoints",
                Description = "Set points for a user",
                MinimumRank = Rank.Streamer,
                SayCooldown = false,
                Category = "Points",
                CommandType = PointCommandType.Set
            });

            defaultPoint.PointCommands.Add(new PointCommand
            {
                CommandName = "addactivepoints",
                Description = "Add points to active users",
                MinimumRank = Rank.Streamer,
                SayCooldown = false,
                Category = "Points",
                CommandType = PointCommandType.AddActive
            });
            return defaultPoint;
        }

        public Task<PointType> GetPointTypeForGame(string gameName)
        {
            return gameSettingsService.GetPointTypeForGame(gameName);
        }

        public Task RegisterDefaultPointForGame(string gameName)
        {
            return gameSettingsService.RegisterDefaultPointForGame(gameName);
        }

        public Task SetPointTypeForGame(string gameName, Guid pointTypeId)
        {
            return gameSettingsService.SetPointTypeForGame(gameName, pointTypeId);
        }

        public async Task<bool> RemovePointsFromUserByUserId(string userId, Guid pointType, long points)
        {
            using var userLock = await UserLocks.AcquireAsync($"{userId}:{pointType}", CancellationToken.None);
            var userPoints = await GetUserPointsByUserId(userId, pointType);
            if (userPoints == null)
            {
                return false;
            }
            if (userPoints.Points < points)
            {
                return false;
            }
            userPoints.Points -= points;
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.UserPoints.Update(userPoints);
            await db.SaveChangesAsync();
            NotifyPointsChanged(userId);
            try
            {
                NumberOfPoints.WithLabels(userPoints.Username, pointType.ToString()).Dec(points);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating metric");
            }
            return true;
        }

        public async Task<bool> RemovePointsFromUserByUsername(string username, Guid pointType, long points)
        {
            var viewer = await viewerFeature.GetViewerByUserName(username);
            if (viewer == null)
            {
                logger.LogWarning("Viewer not found for username {username}", username);
                return false;
            }
            return await RemovePointsFromUserByUserId(viewer.UserId, pointType, points);
        }

        public async Task<UserPoints> GetUserPointsByUserIdAndGame(string userId, string gameName)
        {
            var pointType = await GetPointTypeForGame(gameName);
            return await GetUserPointsByUserId(userId, pointType.GetId());
        }

        public async Task<UserPoints> GetUserPointsByUsernameAndGame(string username, string gameName)
        {
            var pointType = await GetPointTypeForGame(gameName);
            return await GetUserPointsByUsername(username, pointType.GetId());
        }

        public async Task<bool> RemovePointsFromUserByUserIdAndGame(string userId, string gameName, long points)
        {
            var pointType = await GetPointTypeForGame(gameName);
            try
            {
                NumberOfPointsByGame.WithLabels(gameName.ToLower(), pointType.GetId().ToString()).Dec(points);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating metric");
            }
            return await RemovePointsFromUserByUserId(userId, pointType.GetId(), points);
        }

        public async Task<bool> RemovePointsFromUserByUsernameAndGame(string username, string gameName, long points)
        {
            var pointType = await GetPointTypeForGame(gameName);
            try
            {
                NumberOfPointsByGame.WithLabels(gameName.ToLower(), pointType.GetId().ToString()).Dec(points);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating metric");
            }
            return await RemovePointsFromUserByUsername(username, pointType.GetId(), points);
        }

        public async Task<long> AddPointsByUserIdAndGame(string userId, string gameName, long points)
        {
            var pointType = await GetPointTypeForGame(gameName);
            try
            {
                NumberOfPointsByGame.WithLabels(gameName.ToLower(), pointType.GetId().ToString()).Inc(points);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating metric");
            }
            return await AddPointsByUserId(userId, pointType.GetId(), points);
        }

        public async Task<long> AddPointsByUsernameAndGame(string username, string gameName, long points)
        {
            var pointType = await GetPointTypeForGame(gameName);
            try
            {
                NumberOfPointsByGame.WithLabels(gameName.ToLower(), pointType.GetId().ToString()).Inc(points);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating metric");
            }
            return await AddPointsByUsername(username, pointType.GetId(), points);
        }

        public async Task<long> GetMaxPointsByUserIdAndGame(string userId, string gameName, long max)
        {
            var pointType = await GetPointTypeForGame(gameName);
            return await GetMaxPointsByUserId(userId, pointType.GetId(), max);
        }

        public async Task<PointCommand?> GetPointCommand(string pointTypeCommand)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return (await db.PointCommands.GetAsync(x => x.CommandName.Equals(pointTypeCommand), includeProperties: "PointType")).FirstOrDefault();
        }

        public async Task<List<PointCommand>> GetAllPointCommands()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.PointCommands.GetAsync(includeProperties: "PointType");
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommandDefaultName(e.Command);
            switch (command)
            {
                case "loyalty":
                    { 
                        await SayLoyalty(e);
                    }
                    break;
            }
            return CommandResult.Ok();
        }

        private async Task SayLoyalty(CommandEventArgs e)
        {
            var loyaltyMessage = await gameSettingsService.GetStringSetting(
                "loyalty",
                "LoyaltyMessage",
                "{NameWithTitle} Watch Time: [{WatchTime}] - {PointsName}: [#{PointsRank}, {Points} - Messages: [#{MessagesRank}, {Messages}]");
            var loyaltyPointType = await GetPointTypeForGame("loyalty");
            var pointsTask = GetPointsWithRankByUserId(e.UserId, loyaltyPointType.GetId());
            var timeTask = GetUserTimeAndRank(e.Name);
            var messagesTask = GetUserMessagesAndRank(e.Name);
            var titleTask = viewerFeature.GetNameWithTitle(e.Name);
            await Task.WhenAll(pointsTask, timeTask, messagesTask, titleTask);
            var points = pointsTask.Result;
            var time = timeTask.Result;
            var messages = messagesTask.Result;
            loyaltyMessage = loyaltyMessage
                .Replace("{NameWithTitle}", titleTask.Result, StringComparison.OrdinalIgnoreCase)
                .Replace("{WatchTime}", StaticTools.ConvertToCompoundDuration(time.Time), StringComparison.OrdinalIgnoreCase)
                .Replace("{PointsName}", loyaltyPointType.Name, StringComparison.OrdinalIgnoreCase)
                .Replace("{PointsRank}", points.Ranking.ToString(), StringComparison.OrdinalIgnoreCase)
                .Replace("{Points}", points.Points.ToString("N0"), StringComparison.OrdinalIgnoreCase)
                .Replace("{MessagesRank}", messages.Ranking.ToString(), StringComparison.OrdinalIgnoreCase)
                .Replace("{Messages}", messages.MessageCount.ToString("N0"), StringComparison.OrdinalIgnoreCase);
            await RespondWithMessage(e, loyaltyMessage);
        }

        public async Task<ViewerTimeWithRank> GetUserTimeAndRank(string name)
        {
            ViewerTimeWithRank? viewerTime;
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                viewerTime = await db.ViewersTime.GetUserTimeWithRankByUsername(name);
            }
            return viewerTime ?? new ViewerTimeWithRank() { Ranking = int.MaxValue };
        }

        public async Task<ViewerMessageCountWithRank> GetUserMessagesAndRank(string name)
        {
            ViewerMessageCountWithRank? viewerMessage;
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                viewerMessage = await db.ViewerMessageCounts.GetUserMessageCountWithRankByUsername(name);
            }

            return viewerMessage ?? new ViewerMessageCountWithRank { Ranking = int.MaxValue };
        }

        public override async Task Register()
        {
            await RegisterDefaultCommand("loyalty", this, ModuleName);
            logger.LogInformation("Registered commands for {module}", ModuleName);
        }

        public Task<List<PointGamePair>> GetPointTypesForGames()
        {
            return gameSettingsService.GetAllPointTypes();
        }

        public async Task RunFromActionNoResponse(CommandEventArgs e, PointCommand pointCommand, ConcurrentDictionary<string, string> variables)
        {
            switch (pointCommand.CommandType)
            {
                case PointCommandType.Add:
                    {
                        if (e.Args == null || e.Args.Count < 2)
                        {
                            logger.LogWarning("Point command {Command} invoked from action with insufficient arguments (count: {ArgCount})", e.Command, e.Args?.Count ?? 0);
                            return;
                        }
                        var args = e.Args[1];
                        args = string.IsNullOrWhiteSpace(args) ? "" : args.Split(".")[0]; // Remove any additional arguments after the first period
                        if (Int64.TryParse(args, out long amount))
                        {
                            var userId = await viewerFeature.GetViewerId(e.TargetUser);
                            if (userId == null) return;
                            await AddPointsByUsername(e.TargetUser, pointCommand.PointType.GetId(), amount);
                            var userPoints = await GetUserPointsByUsername(e.TargetUser, pointCommand.PointType.GetId());
                            //await SendChatMessage(e.TargetUser, $"Gave you {amount:N0} {pointCommand.PointType.Name}, you now have {userPoints.Points:N0} {pointCommand.PointType.Name}");
                            variables["AmountAdded"] = amount.ToString();
                            variables["TotalPoints"] = userPoints.Points.ToString();
                            logger.LogDebug("Added {amount} {pointType} to {username}", amount, pointCommand.PointType.Name, e.TargetUser);

                        }
                        break;
                    }
                case PointCommandType.Remove:
                    {
                        if (e.Args == null || e.Args.Count < 2)
                        {
                            logger.LogWarning("Point command {Command} invoked from action with insufficient arguments (count: {ArgCount})", e.Command, e.Args?.Count ?? 0);
                            return;
                        }
                        var args = e.Args[1];
                        args = string.IsNullOrWhiteSpace(args) ? "" : args.Split(".")[0]; // Remove any additional arguments after the first period
                        if (Int64.TryParse(args, out long amount))
                        {
                            var userId = await viewerFeature.GetViewerId(e.TargetUser);
                            if (userId == null) return;
                            if (!await RemovePointsFromUserByUsername(e.TargetUser, pointCommand.PointType.GetId(), amount)) return;
                            logger.LogDebug("Removed {amount} {pointType} from {username}", amount, pointCommand.PointType.Name, e.TargetUser);
                        }
                        break;
                    }
                case PointCommandType.Get:
                    //var userPoints = await GetUserPointsByUsername(e.Username, pointCommand.PointType.GetId());
                    //if (userPoints != null)
                    //{
                    //    await SendChatMessage(e.Username, $"You have {userPoints.Points} {pointCommand.PointType.Name}");
                    //}
                    //await SendPointsMessage(e, pointCommand.PointType.GetId());
                    {
                        var pointType = pointCommand.PointType.GetId();
                        var userId = e.UserId;
                        await using var scope = scopeFactory.CreateAsyncScope();
                        var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                        var userPoints = await db.UserPoints.UserPointsByUserIdWithRank(userId, pointType);
                        if (userPoints != null)
                        {
                            variables["TotalPoints"] = userPoints.Points.ToString();
                        }
                        else
                        {
                            variables["TotalPoints"] = "0";
                        }
                    }
                    break;
                case PointCommandType.Set:
                    {
                        var total = await SetPointsFromArguments(e, pointCommand);
                        if (total == null) return;
                        variables["TotalPoints"] = total.Value.ToString();
                        break;
                    }
                case PointCommandType.AddActive:
                    {
                        // "all 100" was the only form that used to work, so any position is accepted.
                        var amount = e.Args?.Select(ParseAmount).FirstOrDefault(x => x != null);
                        if (amount == null)
                        {
                            logger.LogWarning("Point command {Command} invoked from action with insufficient arguments (count: {ArgCount})", e.Command, e.Args?.Count ?? 0);
                            return;
                        }
                        await AddPointsToActiveUsers(pointCommand.PointType.GetId(), amount.Value);
                        break;
                    }
            }
        }

        private static long? ParseAmount(string? text) =>
            long.TryParse(text?.Split('.')[0], out var amount) ? amount : null;

        private async Task<long?> SetPointsFromArguments(CommandEventArgs e, PointCommand pointCommand)
        {
            var amount = e.Args is { Count: >= 2 } ? ParseAmount(e.Args[1]) : null;
            if (amount is null or < 0)
            {
                logger.LogWarning("Point command {Command} needs a username and an amount of 0 or more", e.Command);
                return null;
            }
            var userId = await viewerFeature.GetViewerId(e.TargetUser);
            if (userId == null) return null;
            return await SetPointsByUserId(userId, pointCommand.PointType.GetId(), amount.Value);
        }

        public async Task RunCommand(CommandEventArgs e, PointCommand pointCommand)
        {
            switch (pointCommand.CommandType)
            {
                case PointCommandType.Add:
                    {
                        if (e.Args == null || e.Args.Count < 2)
                        {
                            logger.LogWarning("Point command {Command} invoked with insufficient arguments (count: {ArgCount})", e.Command, e.Args?.Count ?? 0);
                            return;
                        }
                        var args = e.Args[1];
                        args = string.IsNullOrWhiteSpace(args) ? "" : args.Split(".")[0]; // Remove any additional arguments after the first period
                        if (Int64.TryParse(args, out long amount))
                        {
                            var userId = await viewerFeature.GetViewerId(e.TargetUser);
                            if (userId == null) return;
                            await AddPointsByUsername(e.TargetUser, pointCommand.PointType.GetId(), amount);
                            var userPoints = await GetUserPointsByUsername(e.TargetUser, pointCommand.PointType.GetId());
                            var suppressAutomated = e.IsFromAction &&
                                chatNoiseSettings != null &&
                                await chatNoiseSettings.GetSuppressAutomatedPointAddChatMessagesAsync();
                            if (!suppressAutomated)
                            {
                                await SendChatMessage(e.TargetUser, $"Gave you {amount:N0} {pointCommand.PointType.Name}, you now have {userPoints.Points:N0} {pointCommand.PointType.Name}");
                            }
                            
                            logger.LogDebug("Added {amount} {pointType} to {username}", amount, pointCommand.PointType.Name, e.TargetUser);

                        }
                        break;
                    }
                case PointCommandType.Remove:
                    {
                        if (e.Args == null || e.Args.Count < 2)
                        {
                            logger.LogWarning("Point command {Command} invoked with insufficient arguments (count: {ArgCount})", e.Command, e.Args?.Count ?? 0);
                            return;
                        }
                        var args = e.Args[1];
                        args = string.IsNullOrWhiteSpace(args) ? "" : args.Split(".")[0]; // Remove any additional arguments after the first period
                        if (Int64.TryParse(args, out long amount))
                        {
                            var userId = await viewerFeature.GetViewerId(e.TargetUser);
                            if (userId == null) return;
                            if (!await RemovePointsFromUserByUsername(e.TargetUser, pointCommand.PointType.GetId(), amount))
                            {
                                await RespondWithMessage(e, $"{e.TargetUser} doesn't have {amount:N0} {pointCommand.PointType.Name} to remove.");
                                return;
                            }
                            logger.LogDebug("Removed {amount} {pointType} from {username}", amount, pointCommand.PointType.Name, e.TargetUser);
                        }
                        break;
                    }
                case PointCommandType.Get:
                    //var userPoints = await GetUserPointsByUsername(e.Username, pointCommand.PointType.GetId());
                    //if (userPoints != null)
                    //{
                    //    await SendChatMessage(e.Username, $"You have {userPoints.Points} {pointCommand.PointType.Name}");
                    //}
                    await SendPointsMessage(e, pointCommand.PointType.GetId());
                    break;
                case PointCommandType.Set:
                    {
                        var total = await SetPointsFromArguments(e, pointCommand);
                        if (total == null) return;
                        await RespondWithMessage(e, $"{e.TargetUser} now has {total:N0} {pointCommand.PointType.Name}.");
                        break;
                    }
                case PointCommandType.AddActive:
                    {
                        // "all 100" was the only form that used to work, so any position is accepted.
                        var amount = e.Args?.Select(ParseAmount).FirstOrDefault(x => x != null);
                        if (amount == null)
                        {
                            logger.LogWarning("Point command {Command} invoked with insufficient arguments (count: {ArgCount})", e.Command, e.Args?.Count ?? 0);
                            return;
                        }
                        await AddPointsToActiveUsers(pointCommand.PointType.GetId(), amount.Value);
                        break;
                    }
            }
        }

        public async Task AddPointsToActiveUsers(Guid pointType, long points)
        {
            var activeViewers = viewerFeature.GetActiveViewers();
            if (IncludeSubsInActive)
            {
                var onlineViewers = viewerFeature.GetCurrentViewers();
                foreach (var viewer in onlineViewers)
                {
                    if (!activeViewers.Contains(viewer, StringComparer.OrdinalIgnoreCase) && await viewerFeature.IsSubscriber(viewer))
                    {
                        activeViewers.Add(viewer);
                    }
                }
            }
            foreach (var viewer in activeViewers.Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            {
                await AddPointsByUsername(viewer, pointType, points);
            }
        }

        public async Task AddPointsToSubbedUsers(Guid pointType, long points)
        {
            foreach (var viewer in viewerFeature.GetCurrentViewers().Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (await viewerFeature.IsSubscriber(viewer))
                    {
                        await AddPointsByUsername(viewer, pointType, points);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error adding points to subscribed viewer {Viewer}", viewer);
                }
            }
        }

        public async Task AddPointsToAllCurrentUsers(Guid pointType, long points)
        {
            foreach (var viewer in viewerFeature.GetCurrentViewers().Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    await AddPointsByUsername(viewer, pointType, points);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error adding points to current viewer {Viewer}", viewer);
                }
            }
        }

        public async Task<UserPointsWithRank> GetPointsWithRankByUserId(string userId, Guid pointType)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var userPoints = await db.UserPoints.UserPointsByUserIdWithRank(userId, pointType);
            if (userPoints != null) return userPoints;
            var userPointType = await db.PointTypes.GetByIdAsync(pointType);
            return new UserPointsWithRank
            {
                UserId = userId,
                Points = 0,
                Ranking = int.MaxValue,
                Username = "",
                PointType = userPointType ?? new PointType()
            };

        }

        private async Task SendPointsMessage(CommandEventArgs e, Guid pointType)
        {
            var userId = e.UserId;
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var userPoints = await db.UserPoints.UserPointsByUserIdWithRank(userId, pointType);
            var userPointType = await db.PointTypes.GetByIdAsync(pointType);
            if (userPoints != null)
            {
                await RespondWithMessage(e, $"You are ranked #{userPoints.Ranking} and have {userPoints.Points:N0} {userPointType?.Name}");
            } 
            else
            {
                await RespondWithMessage(e, $"You are ranked #N/A and have 0 {userPointType?.Name}");
            }
        }

        public async Task<PagedDataResponse<LeaderPosition>> GetLeaderPositions(PaginationFilter filter, Guid pointType)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var validFilter = new PaginationFilter(filter.Page, filter.Count);
            var term = filter.Filter?.Trim().ToLowerInvariant() ?? string.Empty;
            var nameMatches = db.Viewers.Find(v => v.DisplayName.ToLower().Contains(term)).Select(v => v.UserId);
            var pagedData = db.UserPoints.GetRankedPoints(pointType,
                filter: term.Length == 0 ? null : x => (x.Username.Contains(term) || nameMatches.Contains(x.UserId)),
                offset: (validFilter.Page) * filter.Count,
                limit: filter.Count);

            var totalRecords = 0;
            if (term.Length == 0)
            {
                totalRecords = await db.UserPoints.Find(x => x.PointTypeId == pointType && x.Banned == false).CountAsync();
            }
            else
            {
                totalRecords = await db.UserPoints.Find(x => (x.Username.Contains(term) || nameMatches.Contains(x.UserId)) && x.PointTypeId == pointType && x.Banned == false).CountAsync();
            }
            return new PagedDataResponse<LeaderPosition>
            {
                Data = await displayNameResolver.WithDisplayNamesAsync(pagedData.Select(x => new LeaderPosition { Rank = x.Ranking, Amount = x.Points, UserId = x.UserId, Name = x.Username }).ToList()),
                TotalItems = totalRecords
            };
        }

        public async Task RemoveAllPointsForGame(string gameName)
        {
            var pointType = await GetPointTypeForGame(gameName);
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var points = await db.UserPoints.Find(x => x.PointTypeId == pointType.Id).ToListAsync();
            db.UserPoints.RemoveRange(points);
            await db.SaveChangesAsync();
            foreach (var affectedUserId in points.Select(x => x.UserId).Distinct())
            {
                NotifyPointsChanged(affectedUserId);
            }
            try
            {
                NumberOfPointsByGame.WithLabels(gameName.ToLower(), pointType.GetId().ToString()).Set(0);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating metric");
            }
        }

        private Task StreamStarted(object? sender, EventArgs _)
        {
            ClearAllGaugeLabels(NumberOfPoints);
            ClearAllGaugeLabels(NumberOfPointsByGame);
            return Task.CompletedTask;
        }
        private void ClearAllGaugeLabels(Prometheus.Gauge gauge)
        {
            try
            {
                var labels = gauge.GetAllLabelValues();
                foreach (var label in labels)
                {
                    gauge.RemoveLabelled(label);
                }
                logger.LogInformation("Successfully cleared all labels for gauge {gaugeName}", gauge.Name);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error clearing labels for gauge {gaugeName}", gauge.Name);
            }
        }
    }
}
