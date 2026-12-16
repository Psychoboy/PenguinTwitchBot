using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Games;
using PenguinTwitchBot.Bot.Commands.TicketGames;
using PenguinTwitchBot.Database.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Repository;
using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using NSubstitute;
using System;
using System.Threading.Tasks;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Core.Points
{

    public class PointsSystemTests
    {
        private readonly IViewerFeature _viewerFeatureMock;
        private readonly ILogger<PointsSystem> _loggerMock;
        private readonly IServiceScopeFactory _scopeFactoryMock;
        private readonly IGameSettingsService _gameSettingsServiceMock;
        private readonly IServiceScope _scopeMock;
        private readonly IServiceProvider _serviceProviderMock;
        private readonly IUnitOfWork _unitOfWorkMock;
        private readonly IServiceBackbone _serviceBackbone;
        private readonly ICommandHandler _commandHandler;
        private readonly IBonusTickets _bonusTickets;
        private readonly PenguinTwitchBot.Application.Notifications.IPenguinDispatcher dispatcherSubstitute;
        private readonly PointsSystem _pointsSystem;

        public PointsSystemTests()
        {
            _viewerFeatureMock = Substitute.For<IViewerFeature>();
            _loggerMock = Substitute.For<ILogger<PointsSystem>>();
            _scopeFactoryMock = Substitute.For<IServiceScopeFactory>();
            _gameSettingsServiceMock = Substitute.For<IGameSettingsService>();
            _scopeMock = Substitute.For<IServiceScope>();
            _serviceProviderMock = Substitute.For<IServiceProvider>();
            _unitOfWorkMock = Substitute.For<IUnitOfWork>();
            _serviceBackbone = Substitute.For<IServiceBackbone>();
            _commandHandler = Substitute.For<ICommandHandler>();
            _bonusTickets = Substitute.For<IBonusTickets>();
            dispatcherSubstitute = Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>();

            _scopeFactoryMock.CreateScope().Returns(_scopeMock);
            _scopeMock.ServiceProvider.Returns(_serviceProviderMock);
            _serviceProviderMock.GetService(typeof(IUnitOfWork)).Returns(_unitOfWorkMock);
            _serviceProviderMock.GetService(typeof(IBonusTickets)).Returns(_bonusTickets);

            _pointsSystem = new PointsSystem(
                _viewerFeatureMock,
                _loggerMock,
                _scopeFactoryMock,
                _gameSettingsServiceMock,
                _serviceBackbone,
                dispatcherSubstitute,
                _commandHandler
            );
        }

        [Fact]
        public async Task GetMaxPointsByUserId_ShouldReturnMax_WhenPointsExceedMax()
        {
            // Arrange
            var userId = "user1";
            var pointType = Guid.CreateVersion7();
            var max = 100;
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType, Points = 200 };

            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });

            // Act
            var result = await _pointsSystem.GetMaxPointsByUserId(userId, pointType, max);

            // Assert
            Assert.Equal(max, result);
        }

        [Fact]
        public async Task GetMaxPointsByUserId_ShouldReturnPoints_WhenPointsDoNotExceedMax()
        {
            // Arrange
            var userId = "user1";
            var pointType = Guid.CreateVersion7();
            var max = 100;
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType, Points = 50 };

            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });

            // Act
            var result = await _pointsSystem.GetMaxPointsByUserId(userId, pointType, max);

            // Assert
            Assert.Equal(userPoints.Points, result);
        }

        [Fact]
        public async Task GetUserPointsByUserId_ShouldReturnUserPoints_WhenUserPointsExist()
        {
            // Arrange
            var userId = "user1";
            var pointType = Guid.CreateVersion7();
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType, Points = 100 };

            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });

            // Act
            var result = await _pointsSystem.GetUserPointsByUserId(userId, pointType);

            // Assert
            Assert.Equal(userPoints, result);
        }

        [Fact]
        public async Task GetUserPointsByUserId_ShouldCreateUserPoints_WhenUserPointsDoNotExist()
        {
            // Arrange
            var userId = "user1";
            var pointType = Guid.CreateVersion7();

            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns((UserPoints?)null);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });

            // Act
            var result = await _pointsSystem.GetUserPointsByUserId(userId, pointType);

            // Assert
            await _unitOfWorkMock.UserPoints.Received(1).AddAsync(Arg.Any<UserPoints>());
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task GetUserPointsByUsername_ShouldReturnUserPoints_WhenUserExists()
        {
            // Arrange
            var username = "user1";
            var pointType = Guid.CreateVersion7();
            var viewer = new Viewer { UserId = "user1" };
            var userPoints = new UserPoints { UserId = viewer.UserId, PointTypeId = pointType, Points = 100 };

            _viewerFeatureMock.GetViewerByUserName(username).Returns(viewer);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(viewer.UserId, pointType).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId("user1").Returns(new Viewer { UserId = "user1" });

            // Act
            var result = await _pointsSystem.GetUserPointsByUsername(username, pointType);

            // Assert
            Assert.Equal(userPoints, result);
        }

        [Fact]
        public async Task GetUserPointsByUsername_ShouldLogWarning_WhenUserDoesNotExist()
        {
            // Arrange
            var username = "user1";
            var pointType = Guid.CreateVersion7();

            _viewerFeatureMock.GetViewerByUserName(username).Returns((Viewer?)null);

            // Act
            var result = await _pointsSystem.GetUserPointsByUsername(username, pointType);

            // Assert
            Assert.NotNull(result);
        }

        [Fact]
        public async Task StartAsync_ShouldCreateInitialDataIfNeeded()
        {
            // Arrange
            var cancellationToken = new CancellationToken();
            var pointTypes = new List<PointType>();

            _unitOfWorkMock.PointTypes.GetAllAsync().Returns(pointTypes);

            // Act
            await _pointsSystem.StartAsync(cancellationToken);

            // Assert
            await _unitOfWorkMock.PointTypes.Received(1).AddAsync(Arg.Any<PointType>());
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task GetPointTypeById_ShouldReturnPointType_WhenPointTypeExists()
        {
            // Arrange
            var pointTypeId = Guid.CreateVersion7();
            var pointType = new PointType { Id = pointTypeId };

            _unitOfWorkMock.PointTypes.GetByIdAsync(pointTypeId).Returns(pointType);

            // Act
            var result = await _pointsSystem.GetPointTypeById(pointTypeId);

            // Assert
            Assert.Equal(pointType, result);
        }

        [Fact]
        public async Task GetPointTypes_ShouldReturnAllPointTypes()
        {
            // Arrange
            var pointTypes = new List<PointType> { new PointType { Id = Guid.CreateVersion7() }, new PointType { Id = Guid.CreateVersion7() } };

            _unitOfWorkMock.PointTypes.GetAsync(includeProperties: "PointCommands").Returns(pointTypes);

            // Act
            var result = await _pointsSystem.GetPointTypes();

            // Assert
            Assert.Equal(pointTypes, result);
        }

        [Fact]
        public async Task AddPointType_ShouldAddAndSavePointType()
        {
            // Arrange
            var pointType = new PointType { Id = Guid.CreateVersion7() };

            // Act
            await _pointsSystem.AddPointType(pointType);

            // Assert
            await _unitOfWorkMock.PointTypes.Received(1).AddAsync(pointType);
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task UpdatePointType_ShouldUpdateAndSavePointType()
        {
            // Arrange
            var pointType = new PointType { Id = Guid.CreateVersion7() };

            // Act
            await _pointsSystem.UpdatePointType(pointType);

            // Assert
            _unitOfWorkMock.PointTypes.Received(1).Update(pointType);
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task DeletePointType_ShouldRemoveAndSavePointType_WhenPointTypeExists()
        {
            // Arrange
            var pointTypeId = Guid.CreateVersion7();
            var pointType = new PointType { Id = pointTypeId };

            _unitOfWorkMock.PointTypes.GetByIdAsync(pointTypeId).Returns(pointType);

            // Act
            await _pointsSystem.DeletePointType(pointTypeId);

            // Assert
            _unitOfWorkMock.PointTypes.Received(1).Remove(pointType);
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task RemovePointsFromUserByUserId_ShouldRemovePoints_WhenUserPointsExistAndSufficient()
        {
            // Arrange
            var userId = "user1";
            var pointType = Guid.CreateVersion7();
            var points = 50;
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType, Points = 100 };

            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });

            // Act
            var result = await _pointsSystem.RemovePointsFromUserByUserId(userId, pointType, points);

            // Assert
            Assert.True(result);
            _unitOfWorkMock.UserPoints.Received(1).Update(Arg.Is<UserPoints>(up => up.Points == 50));
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task RemovePointsFromUserByUserId_ShouldReturnFalse_WhenUserPointsDoNotExist()
        {
            // Arrange
            var userId = "user1";
            var pointType = Guid.CreateVersion7();
            var points = 50;

            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns((UserPoints?)null);

            // Act
            var result = await _pointsSystem.RemovePointsFromUserByUserId(userId, pointType, points);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public async Task RemovePointsFromUserByUserId_ShouldReturnFalse_WhenUserPointsInsufficient()
        {
            // Arrange
            var userId = "user1";
            var pointType = Guid.CreateVersion7();
            var points = 50;
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType, Points = 30 };

            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns(userPoints);

            // Act
            var result = await _pointsSystem.RemovePointsFromUserByUserId(userId, pointType, points);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public async Task SetPointsByUserId_ShouldSetBalanceAndPersist()
        {
            const string userId = "user1";
            var pointType = Guid.CreateVersion7();
            var userPoints = new UserPoints { UserId = userId, Username = "viewer", PointTypeId = pointType, Points = 30 };
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId, Username = "viewer" });

            var result = await _pointsSystem.SetPointsByUserId(userId, pointType, 75);

            Assert.Equal(75, result);
            Assert.Equal(75, userPoints.Points);
            _unitOfWorkMock.UserPoints.Received(1).Update(userPoints);
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task SetPointsByUserId_ShouldRejectNegativeBalance()
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _pointsSystem.SetPointsByUserId("user1", Guid.CreateVersion7(), -1));
            _unitOfWorkMock.UserPoints.DidNotReceiveWithAnyArgs().Update(default!);
        }

        [Fact]
        public async Task AddPointsToActiveUsers_AwardsEveryActiveViewerBeforeReturning()
        {
            var pointTypeId = Guid.CreateVersion7();
            _viewerFeatureMock.GetActiveViewers().Returns(["viewer1", "viewer2"]);
            _viewerFeatureMock.GetCurrentViewers().Returns([]);
            _viewerFeatureMock.GetViewerByUserName(Arg.Any<string>()).Returns(call =>
            {
                var username = call.Arg<string>();
                return new Viewer { UserId = username, Username = username };
            });
            _viewerFeatureMock.GetViewerByUserId(Arg.Any<string>()).Returns(call =>
            {
                var userId = call.Arg<string>();
                return new Viewer { UserId = userId, Username = userId };
            });
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(Arg.Any<string>(), pointTypeId).Returns((UserPoints?)null);

            await _pointsSystem.AddPointsToActiveUsers(pointTypeId, 8);

            await _unitOfWorkMock.UserPoints.Received(1).AddAsync(Arg.Is<UserPoints>(points => points.UserId == "viewer1" && points.Points == 8));
            await _unitOfWorkMock.UserPoints.Received(1).AddAsync(Arg.Is<UserPoints>(points => points.UserId == "viewer2" && points.Points == 8));
            await _unitOfWorkMock.Received(2).SaveChangesAsync();
        }

        [Fact]
        public async Task RemovePointsFromUserByUsername_ShouldRemovePoints_WhenUserExistsAndSufficient()
        {
            // Arrange
            var username = "user1";
            var pointType = Guid.CreateVersion7();
            var points = 50;
            var viewer = new Viewer { UserId = "user1" };
            var userPoints = new UserPoints { UserId = viewer.UserId, PointTypeId = pointType, Points = 100 };

            _viewerFeatureMock.GetViewerByUserName(username).Returns(viewer);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(viewer.UserId, pointType).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId("user1").Returns(new Viewer { UserId = "user1" });

            // Act
            var result = await _pointsSystem.RemovePointsFromUserByUsername(username, pointType, points);

            // Assert
            Assert.True(result);
            _unitOfWorkMock.UserPoints.Received(1).Update(Arg.Is<UserPoints>(up => up.Points == 50));
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task RemovePointsFromUserByUsername_ShouldReturnFalse_WhenUserDoesNotExist()
        {
            // Arrange
            var username = "user1";
            var pointType = Guid.CreateVersion7();
            var points = 50;

            _viewerFeatureMock.GetViewerByUserName(username).Returns((Viewer?)null);

            // Act
            var result = await _pointsSystem.RemovePointsFromUserByUsername(username, pointType, points);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public async Task GetUserPointsByUserIdAndGame_ShouldReturnUserPoints()
        {
            // Arrange
            var userId = "user1";
            var gameName = "game1";
            var pointType = new PointType { Id = Guid.CreateVersion7() };
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType.Id, Points = 100 };

            _gameSettingsServiceMock.GetPointTypeForGame(gameName).Returns(pointType);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType.Id).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });

            // Act
            var result = await _pointsSystem.GetUserPointsByUserIdAndGame(userId, gameName);

            // Assert
            Assert.Equal(userPoints, result);
        }

        [Fact]
        public async Task GetUserPointsByUsernameAndGame_ShouldReturnUserPoints()
        {
            // Arrange
            var username = "user1";
            var gameName = "game1";
            var pointType = new PointType { Id = Guid.CreateVersion7() };
            var viewer = new Viewer { UserId = "user1" };
            var userPoints = new UserPoints { UserId = viewer.UserId, PointTypeId = pointType.Id, Points = 100 };

            _viewerFeatureMock.GetViewerByUserName(username).Returns(viewer);
            _gameSettingsServiceMock.GetPointTypeForGame(gameName).Returns(pointType);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(viewer.UserId, pointType.Id).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId("user1").Returns(new Viewer { UserId = "user1" });

            // Act
            var result = await _pointsSystem.GetUserPointsByUsernameAndGame(username, gameName);

            // Assert
            Assert.Equal(userPoints, result);
        }

        [Fact]
        public async Task RemovePointsFromUserByUserIdAndGame_ShouldRemovePoints_WhenUserPointsExistAndSufficient()
        {
            // Arrange
            var userId = "user1";
            var gameName = "game1";
            var points = 50;
            var pointType = new PointType { Id = Guid.CreateVersion7() };
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType.Id, Points = 100 };

            _gameSettingsServiceMock.GetPointTypeForGame(gameName).Returns(pointType);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType.Id).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });

            // Act
            var result = await _pointsSystem.RemovePointsFromUserByUserIdAndGame(userId, gameName, points);

            // Assert
            Assert.True(result);
            _unitOfWorkMock.UserPoints.Received(1).Update(Arg.Is<UserPoints>(up => up.Points == 50));
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task RemovePointsFromUserByUsernameAndGame_ShouldRemovePoints_WhenUserExistsAndSufficient()
        {
            // Arrange
            var username = "user1";
            var gameName = "game1";
            var points = 50;
            var pointType = new PointType { Id = Guid.CreateVersion7() };
            var viewer = new Viewer { UserId = "user1" };
            var userPoints = new UserPoints { UserId = viewer.UserId, PointTypeId = pointType.Id, Points = 100 };

            _viewerFeatureMock.GetViewerByUserName(username).Returns(viewer);
            _gameSettingsServiceMock.GetPointTypeForGame(gameName).Returns(pointType);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(viewer.UserId, pointType.Id).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId("user1").Returns(new Viewer { UserId = "user1" });

            // Act
            var result = await _pointsSystem.RemovePointsFromUserByUsernameAndGame(username, gameName, points);

            // Assert
            Assert.True(result);
            _unitOfWorkMock.UserPoints.Received(1).Update(Arg.Is<UserPoints>(up => up.Points == 50));
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task AddPointsByUserIdAndGame_ShouldAddPoints()
        {
            // Arrange
            var userId = "user1";
            var gameName = "game1";
            var points = 100;
            var pointType = new PointType { Id = Guid.CreateVersion7() };
            var viewer = new Viewer { UserId = "user1", Username = "TestUser" };
            var userPoints = new UserPoints { UserId = viewer.UserId, Username = viewer.Username, PointTypeId = pointType.Id, Points = 100 };

            _gameSettingsServiceMock.GetPointTypeForGame(gameName).Returns(pointType);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(viewer);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(viewer.UserId, pointType.Id).Returns(userPoints);

            // Act
            await _pointsSystem.AddPointsByUserIdAndGame(userId, gameName, points);

            // Assert
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
            _unitOfWorkMock.UserPoints.Received(1).Update(Arg.Is<UserPoints>(up => up.Points == 200));
        }

        [Fact]
        public async Task AddPointsByUserId_SerializesConcurrentCallsForSameUserAndPointType()
        {
            // Arrange
            var userId = $"user-{Guid.NewGuid():N}";
            var pointType = Guid.CreateVersion7();
            var viewer = new Viewer { UserId = userId, Username = "TestUser" };
            var concurrentCount = 0;
            var maxObservedConcurrency = 0;
            var gate = new object();

            async Task<UserPoints?> SimulateSlowLookup(NSubstitute.Core.CallInfo _)
            {
                lock (gate)
                {
                    concurrentCount++;
                    maxObservedConcurrency = Math.Max(maxObservedConcurrency, concurrentCount);
                }
                await Task.Delay(50);
                lock (gate)
                {
                    concurrentCount--;
                }
                return null;
            }

            _viewerFeatureMock.GetViewerByUserId(userId).Returns(viewer);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns(SimulateSlowLookup);

            // Act
            await Task.WhenAll(
                _pointsSystem.AddPointsByUserId(userId, pointType, 10),
                _pointsSystem.AddPointsByUserId(userId, pointType, 10));

            // Assert
            Assert.Equal(1, maxObservedConcurrency);
        }

        [Fact]
        public async Task AddPointsByUserIdOnce_AwardsAndPersistsMarkerOnlyOnce()
        {
            var userId = $"user-{Guid.NewGuid():N}";
            var pointTypeId = Guid.CreateVersion7();
            const string operationId = "starship-expedition-station-payout";
            var viewer = new Viewer { UserId = userId, Username = "TestUser" };
            var settingsRows = new List<Setting>();
            UserPoints? storedPoints = null;
            var settingsRepository = Substitute.For<ISettingsRepository>();
            settingsRepository.GetAsync(
                    Arg.Any<Expression<Func<Setting, bool>>>(),
                    Arg.Any<Func<IQueryable<Setting>, IOrderedQueryable<Setting>>>(),
                    Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<string>())
                .Returns(call =>
                {
                    var predicate = call.Arg<Expression<Func<Setting, bool>>>().Compile();
                    return Task.FromResult(settingsRows.Where(predicate).ToList());
                });
            settingsRepository.AddAsync(Arg.Any<Setting>())
                .Returns(call =>
                {
                    settingsRows.Add(call.Arg<Setting>());
                    return default(ValueTask<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<Setting>>);
                });

            _unitOfWorkMock.Settings.Returns(settingsRepository);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointTypeId).Returns(_ => storedPoints);
            _unitOfWorkMock.UserPoints.AddAsync(Arg.Any<UserPoints>())
                .Returns(call =>
                {
                    storedPoints = call.Arg<UserPoints>();
                    return default(ValueTask<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<UserPoints>>);
                });
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(viewer);

            var firstSettlement = await _pointsSystem.AddPointsByUserIdOnce(userId, pointTypeId, 25, operationId);
            var retriedSettlement = await _pointsSystem.AddPointsByUserIdOnce(userId, pointTypeId, 25, operationId);

            Assert.True(firstSettlement);
            Assert.True(retriedSettlement);
            Assert.Equal(25, storedPoints!.Points);
            Assert.Single(settingsRows);
            Assert.Equal("points_award_once:" + operationId, settingsRows[0].Name);
            Assert.Equal($"{userId}:{pointTypeId}:25", settingsRows[0].StringSetting);
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task RemovePointsFromUserByUserId_SerializesConcurrentCallsForSameUserAndPointType()
        {
            // Arrange
            var userId = $"user-{Guid.NewGuid():N}";
            var pointType = Guid.CreateVersion7();
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType, Points = 100 };
            var concurrentCount = 0;
            var maxObservedConcurrency = 0;
            var gate = new object();

            async Task<UserPoints?> SimulateSlowLookup(NSubstitute.Core.CallInfo _)
            {
                lock (gate)
                {
                    concurrentCount++;
                    maxObservedConcurrency = Math.Max(maxObservedConcurrency, concurrentCount);
                }
                await Task.Delay(50);
                lock (gate)
                {
                    concurrentCount--;
                }
                return userPoints;
            }

            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType).Returns(SimulateSlowLookup);

            // Act
            var results = await Task.WhenAll(
                _pointsSystem.RemovePointsFromUserByUserId(userId, pointType, 10),
                _pointsSystem.RemovePointsFromUserByUserId(userId, pointType, 10));

            // Assert
            Assert.Equal(1, maxObservedConcurrency);
            Assert.All(results, Assert.True);
            Assert.Equal(80, userPoints.Points);
        }

        [Fact]
        public async Task AddPointsByUserId_DoesNotSerialize_ConcurrentCallsForDifferentUsers()
        {
            // Arrange
            var userIdA = $"user-{Guid.NewGuid():N}";
            var userIdB = $"user-{Guid.NewGuid():N}";
            var pointType = Guid.CreateVersion7();
            var bothEntered = new TaskCompletionSource();
            var entryCount = 0;

            async Task<UserPoints?> SimulateSlowLookup(NSubstitute.Core.CallInfo callInfo)
            {
                if (Interlocked.Increment(ref entryCount) == 2)
                {
                    bothEntered.TrySetResult();
                }
                await bothEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
                return null;
            }

            _viewerFeatureMock.GetViewerByUserId(userIdA).Returns(new Viewer { UserId = userIdA });
            _viewerFeatureMock.GetViewerByUserId(userIdB).Returns(new Viewer { UserId = userIdB });
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userIdA, pointType).Returns(SimulateSlowLookup);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userIdB, pointType).Returns(SimulateSlowLookup);

            // Act
            await Task.WhenAll(
                _pointsSystem.AddPointsByUserId(userIdA, pointType, 10),
                _pointsSystem.AddPointsByUserId(userIdB, pointType, 10));

            // Assert
            Assert.Equal(2, entryCount);
        }

        [Fact]
        public async Task AddPointsByUsernameAndGame_ShouldAddPoints()
        {
            // Arrange
            var username = "testuser";
            var gameName = "game1";
            var points = 100;
            var pointType = new PointType { Id = Guid.CreateVersion7() };
            var viewer = new Viewer { UserId = "user1", Username = username };
            var userId = "user1";
            var userPoints = new UserPoints { UserId = viewer.UserId, Username = viewer.Username, PointTypeId = pointType.Id, Points = 100 };

            _viewerFeatureMock.GetViewerByUserName(username).Returns(viewer);
            _gameSettingsServiceMock.GetPointTypeForGame(gameName).Returns(pointType);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(viewer);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(viewer.UserId, pointType.Id).Returns(userPoints);

            // Act
            await _pointsSystem.AddPointsByUsernameAndGame(username, gameName, points);

            // Assert
            await _unitOfWorkMock.Received(1).SaveChangesAsync();
            _unitOfWorkMock.UserPoints.Received(1).Update(Arg.Is<UserPoints>(up => up.Points == 200));
        }

        [Fact]
        public async Task GetMaxPointsByUserIdAndGame_ShouldReturnMax_WhenPointsExceedMax()
        {
            // Arrange
            var userId = "user1";
            var gameName = "game1";
            var max = 100;
            var pointType = new PointType { Id = Guid.CreateVersion7() };
            var userPoints = new UserPoints { UserId = userId, PointTypeId = pointType.Id, Points = 200 };

            _gameSettingsServiceMock.GetPointTypeForGame(gameName).Returns(pointType);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, pointType.Id).Returns(userPoints);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(new Viewer { UserId = userId });

            // Act
            var result = await _pointsSystem.GetMaxPointsByUserIdAndGame(userId, gameName, max);

            // Assert
            Assert.Equal(max, result);
        }

        [Fact]
        public async Task RunCommand_Get_ShouldRespondIfUserDoesNotExist()
        {
            var eventArgs = new PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs
            {
                Name = "nonexistentuser",
                UserId = "nonexistentuserid",
                DisplayName = "NonExistentUser",
                Arg = "!points",
                IsMod = false,
                IsBroadcaster = false
            };
            await _pointsSystem.RunCommand(eventArgs, new PointCommand
            {
                PointType = new PointType { Id = Guid.CreateVersion7() },
                CommandType = PointCommandType.Get,
            });

            await _serviceBackbone.Received(1).SendChatMessage("NonExistentUser", Arg.Is<string>(s => s.Contains("You are ranked #N/A and have 0")), true);
        }

        private PointCommand GivenPointCommand(PointCommandType type, string userId, string userName, UserPoints balance)
        {
            var viewer = new Viewer { UserId = userId, Username = userName };
            balance.Username = userName;
            _viewerFeatureMock.GetViewerId(userName).Returns(userId);
            _viewerFeatureMock.GetViewerByUserName(userName).Returns(viewer);
            _viewerFeatureMock.GetViewerByUserId(userId).Returns(viewer);
            _unitOfWorkMock.UserPoints.GetUserPointsByUserId(userId, balance.PointTypeId).Returns(balance);
            return new PointCommand
            {
                PointType = new PointType { Id = balance.PointTypeId, Name = "Points" },
                CommandType = type
            };
        }

        private static PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs FromStreamer(params string[] args) => new()
        {
            Name = "streamer",
            DisplayName = "Streamer",
            UserId = "streamerid",
            Args = [.. args],
            TargetUser = args[0]
        };

        private Task RunPointCommand(bool fromAction, PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs e, PointCommand command, System.Collections.Concurrent.ConcurrentDictionary<string, string>? variables = null) =>
            fromAction ? _pointsSystem.RunFromActionNoResponse(e, command, variables ?? new()) : _pointsSystem.RunCommand(e, command);

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task PointCommand_Remove_TakesFromTheNamedPerson(bool fromAction)
        {
            var type = Guid.CreateVersion7();
            var streamer = new UserPoints { UserId = "streamerid", PointTypeId = type, Points = 1000 };
            GivenPointCommand(PointCommandType.Remove, "streamerid", "streamer", streamer);
            var viewer = new UserPoints { UserId = "viewerid", PointTypeId = type, Points = 1000 };
            var command = GivenPointCommand(PointCommandType.Remove, "viewerid", "viewer", viewer);

            await RunPointCommand(fromAction, FromStreamer("viewer", "100"), command);

            Assert.Equal(900, viewer.Points);
            Assert.Equal(1000, streamer.Points);
        }

        [Fact]
        public async Task RunCommand_Remove_SaysSo_WhenThePersonHasTooFew()
        {
            var viewer = new UserPoints { UserId = "viewerid", PointTypeId = Guid.CreateVersion7(), Points = 50 };
            var command = GivenPointCommand(PointCommandType.Remove, "viewerid", "viewer", viewer);

            await _pointsSystem.RunCommand(FromStreamer("viewer", "100"), command);

            Assert.Equal(50, viewer.Points);
            await _serviceBackbone.Received(1).SendChatMessage("Streamer", Arg.Is<string>(s => s.Contains("viewer doesn't have 100 Points")), true);
        }

        [Theory]
        [InlineData(true, "250", 250)]
        [InlineData(false, "250", 250)]
        [InlineData(true, "0", 0)]
        [InlineData(false, "0", 0)]
        [InlineData(true, "-5", 1000)]
        [InlineData(false, "-5", 1000)]
        [InlineData(true, "lots", 1000)]
        [InlineData(false, "lots", 1000)]
        public async Task PointCommand_Set_ChangesTheBalance(bool fromAction, string amount, long expected)
        {
            var viewer = new UserPoints { UserId = "viewerid", PointTypeId = Guid.CreateVersion7(), Points = 1000 };
            var command = GivenPointCommand(PointCommandType.Set, "viewerid", "viewer", viewer);

            await RunPointCommand(fromAction, FromStreamer("viewer", amount), command);

            Assert.Equal(expected, viewer.Points);
        }

        [Fact]
        public async Task RunFromActionNoResponse_Set_SetsTotalPoints()
        {
            var viewer = new UserPoints { UserId = "viewerid", PointTypeId = Guid.CreateVersion7(), Points = 1000 };
            var command = GivenPointCommand(PointCommandType.Set, "viewerid", "viewer", viewer);
            var variables = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();

            await RunPointCommand(true, FromStreamer("viewer", "250"), command, variables);

            Assert.Equal("250", variables["TotalPoints"]);
        }

        [Theory]
        [InlineData(true, "100")]
        [InlineData(false, "100")]
        [InlineData(true, "all", "100")]
        [InlineData(false, "all", "100")]
        public async Task PointCommand_AddActive_TakesTheAmountOnItsOwn(bool fromAction, params string[] args)
        {
            var viewer = new UserPoints { UserId = "viewerid", PointTypeId = Guid.CreateVersion7(), Points = 5 };
            var command = GivenPointCommand(PointCommandType.AddActive, "viewerid", "viewer", viewer);
            _viewerFeatureMock.GetActiveViewers().Returns(["viewer"]);
            _viewerFeatureMock.GetCurrentViewers().Returns([]);

            await RunPointCommand(fromAction, FromStreamer(args), command);

            Assert.Equal(105, viewer.Points);
        }
    }
}
