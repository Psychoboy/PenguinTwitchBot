using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Database.Bot.Core;
using PenguinTwitchBot.Bot.Events;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Bot.TwitchServices;
// using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Database.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MockQueryable.NSubstitute;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
using PenguinTwitchBot.TwitchApi.EventSub;

namespace PenguinTwitchBot.Test.Bot.Commands.Features
{
    public class ViewerFeatureTests
    {
        private readonly ILogger<ViewerFeature> logger;
        private readonly ICommandHandler commandHandler;
        private readonly PenguinTwitchBot.Application.Notifications.IPenguinDispatcher dispatcherSubstitute;
        private readonly IServiceScope scope;
        private readonly IServiceBackbone serviceBackbone;
        private readonly ITwitchService twitchService;
        private readonly IServiceScopeFactory scopeFactory;
        private readonly IUnitOfWork dbContext;
        private readonly IServiceProvider serviceProvider;
        private readonly Viewer testViewer;
        private readonly IQueryable<Viewer> viewerQueryable;
        private readonly IQueryable<Viewer> emptyViewerQueryable;
        private readonly ViewerFeature viewerFeature;

        public ViewerFeatureTests()
        {
            scopeFactory = Substitute.For<IServiceScopeFactory>();
            dbContext = Substitute.For<IUnitOfWork>();
            serviceProvider = Substitute.For<IServiceProvider>();
            scope = Substitute.For<IServiceScope>();
            serviceBackbone = Substitute.For<IServiceBackbone>();
            twitchService = Substitute.For<ITwitchService>();
            logger = Substitute.For<ILogger<ViewerFeature>>();
            commandHandler = Substitute.For<ICommandHandler>();
            dispatcherSubstitute = Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>();

            scopeFactory.CreateScope().Returns(scope);
            scope.ServiceProvider.Returns(serviceProvider);
            serviceProvider.GetService(typeof(IUnitOfWork)).Returns(dbContext);

            testViewer = new Viewer { Id = Guid.CreateVersion7(), UserId = "1", Username = "test", DisplayName = "Test", Title = "Test Title" };
            viewerQueryable = new List<Viewer> { testViewer }.BuildMockDbSet().AsQueryable();
            emptyViewerQueryable = new List<Viewer> { }.BuildMockDbSet().AsQueryable();

            viewerFeature = new ViewerFeature(logger, serviceBackbone, twitchService, scopeFactory, dispatcherSubstitute, commandHandler);
        }

        [Fact]
        public async Task GetViewer_ShouldReturnViewer()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            //Act
            var result = await viewerFeature.GetViewerById(testViewer.Id);

            //Assert
            Assert.Equal(testViewer, result);
        }

        [Fact]
        public async Task SaveViewer_ShouldSaveViewer()
        {
            //Arrange

            //Act
            await viewerFeature.SaveViewer(testViewer);

            //Assert
            dbContext.Viewers.Received(1).Update(testViewer);
            await dbContext.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task SearchForViewer_ShouldReturnViewer()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            //Act
            var result = await viewerFeature.SearchForViewer("test");

            //Assert
            Assert.Equal(testViewer, result.First());
        }

        [Fact]
        public async Task SearchForViewer_MatchesUsernameOrDisplayName()
        {
            System.Linq.Expressions.Expression<Func<Viewer, bool>>? predicate = null;
            dbContext.Viewers.Find(Arg.Do<System.Linq.Expressions.Expression<Func<Viewer, bool>>>(e => predicate = e)).Returns(viewerQueryable);

            await viewerFeature.SearchForViewer("Cool");

            var matches = predicate!.Compile();
            Assert.True(matches(new Viewer { Username = "somecooluser", DisplayName = "" }));
            Assert.True(matches(new Viewer { Username = "user123", DisplayName = "TheCoolOne" }));
            Assert.False(matches(new Viewer { Username = "user123", DisplayName = "Other" }));
        }

        [Fact]
        public async Task GetDisplayName_ShouldReturn()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            //Act
            var result = await viewerFeature.GetDisplayNameByUsername("test");

            //Assert
            Assert.Equal("Test", result);
        }

        [Fact]
        public async Task GetNameWithTitle_ShouldReturn()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            //Act
            var result = await viewerFeature.GetNameWithTitle("test");

            //Assert
            Assert.Equal("[Test Title] Test", result);
        }

        [Fact]
        public async Task IsSubscriber_UserDoesNotExist_ShouldReturnFalse()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(emptyViewerQueryable);

            //Act
            var result = await viewerFeature.IsSubscriber("test");

            //Assert
            Assert.False(result);
        }

        [Fact]
        public async Task IsSubscriber_UserDoesExist_ShouldReturnTrue()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);
            testViewer.isSub = true;
            //Act
            var result = await viewerFeature.IsSubscriber("test");

            //Assert
            Assert.True(result);
        }

        [Fact]
        public async Task IsSubscriber_UserDoesExist_ShouldReturnFalse()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);
            testViewer.isSub = false;
            //Act
            var result = await viewerFeature.IsSubscriber("test");

            //Assert
            Assert.False(result);
        }

        [Fact]
        public async Task IsModerator_UserDoesNotExist_ShouldReturnFalse()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(emptyViewerQueryable);

            //Act
            var result = await viewerFeature.IsModerator("test");

            //Assert
            Assert.False(result);
        }

        [Fact]
        public async Task IsModerator_UserDoesExist_ShouldReturnTrue()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);
            testViewer.isMod = true;
            //Act
            var result = await viewerFeature.IsModerator("test");

            //Assert
            Assert.True(result);
        }

        [Fact]
        public async Task IsModerator_UserDoesExist_ShouldReturnFalse()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);
            testViewer.isMod = false;
            //Act
            var result = await viewerFeature.IsModerator("test");

            //Assert
            Assert.False(result);
        }

        [Fact]
        public async Task OnSubscription_ShouldAddSub()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            //Act
            serviceBackbone.SubscriptionEvent += Raise.Event<PenguinTwitchBot.TwitchApi.EventSub.AsyncEventHandler<SubscriptionEventArgs>>(this, new SubscriptionEventArgs { Name = "test" });

            //Assert
            dbContext.Viewers.Received(1).Update(Arg.Any<Viewer>());
            await dbContext.Received(1).SaveChangesAsync();
            Assert.True(testViewer.isSub);
        }

        [Fact]
        public async Task OnSubscriptionEnd_ShouldAddSub()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);
            testViewer.isSub = false;
            //Act
            serviceBackbone.SubscriptionEndEvent += Raise.Event<PenguinTwitchBot.TwitchApi.EventSub.AsyncEventHandler<SubscriptionEndEventArgs>>(this, new SubscriptionEndEventArgs { Name = "test" });

            //Assert
            dbContext.Viewers.Received(1).Update(Arg.Any<Viewer>());
            await dbContext.Received(1).SaveChangesAsync();
            Assert.False(testViewer.isSub);
        }

        [Fact]
        public void OnCheer_ShouldUpdate()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);
            //Act
            serviceBackbone.CheerEvent += Raise.Event<PenguinTwitchBot.TwitchApi.EventSub.AsyncEventHandler<CheerEventArgs>>(this, new CheerEventArgs { Name = "test", IsAnonymous = false });

            //Assert
            Assert.Contains(testViewer.Username, viewerFeature.GetCurrentViewers());
        }

        [Fact]
        public async Task OnChatMessage_ShouldUpdateUser()
        {
            //Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            //Act
            await viewerFeature.OnChatMessage(new ChatMessageEventArgs { Name = "test", UserId = "1", IsBroadcaster = true, IsMod = true, IsSub = true, DisplayName = "NewDisplayName", IsVip = true });

            //Assert
            dbContext.Viewers.Received(1).Update(Arg.Any<Viewer>());
            await dbContext.Received(1).SaveChangesAsync();
            Assert.True(testViewer.isSub);
            Assert.True(testViewer.isMod);
            Assert.True(testViewer.isVip);
            Assert.True(testViewer.isBroadcaster);
            Assert.Contains(testViewer.Username, viewerFeature.GetActiveViewers());
            Assert.Equal(DateTime.UtcNow, testViewer.LastSeen, new TimeSpan(0, 1, 0));
        }

        [Fact]
        public async Task OnCommand_Lurk_ShouldAddToActive()
        {
            //Arrange           
            commandHandler.GetCommandDefaultName("lurk").Returns("lurk");

            //Act
            await viewerFeature.OnCommand(new(), new CommandEventArgs { Name = "test", Command = "lurk" });

            //Assert
            Assert.Contains(testViewer.Username, viewerFeature.GetActiveViewers());
        }

        [Fact]
        public async Task GetFollowerAsync_ShouldReturnFollowerFromTwitch()
        {
            //Arrange
            var testFollower = new Follower { Username = "testfollower", DisplayName = "TestFollowerDisplay", FollowDate = DateTime.Now };
            twitchService.GetUserFollow("test").Returns(testFollower);

            //Act
            var result = await viewerFeature.GetFollowerAsync("test");

            //Assert
            Assert.Equal(testFollower, result);
        }

        [Fact]
        public async Task GetFollowerAsync_ShouldReturnNull()
        {
            //Arrange
            var testFollower = new Follower { Username = "testfollower", DisplayName = "TestFollowerDisplay", FollowDate = DateTime.Now };
            twitchService.GetUserFollow("test").ReturnsNull();

            //Act
            var result = await viewerFeature.GetFollowerAsync("test");

            //Assert
            Assert.Null(result);
        }

        [Fact]
        public async Task IsFollower_ShouldReturnFalse()
        {
            //Arrange
            var testFollower = new Follower { Username = "testfollower", DisplayName = "TestFollowerDisplay", FollowDate = DateTime.Now };
            twitchService.GetUserFollow("test").ReturnsNull();

            //Act
            var result = await viewerFeature.IsFollowerByUsername("test");

            //Assert
            Assert.False(result);
        }

        [Fact]
        public async Task IsFollower_ShouldReturnTrue()
        {
            //Arrange
            var testFollower = new Follower { Username = "testfollower", DisplayName = "TestFollowerDisplay", FollowDate = DateTime.Now };
            twitchService.GetUserFollow("test").Returns(testFollower);

            //Act
            var result = await viewerFeature.IsFollowerByUsername("test");

            //Assert
            Assert.True(result);
        }

        [Fact]
        public async Task GetViewerByUserName_SecondCall_DoesNotHitDatabase()
        {
            // Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            // Act
            await viewerFeature.GetViewerByUserName("test");
            await viewerFeature.GetViewerByUserName("test");

            // Assert — DB should only be queried once; second call served from cache
            dbContext.Viewers.Received(1).Find(Arg.Any<System.Linq.Expressions.Expression<Func<Viewer, bool>>>());
        }

        [Fact]
        public async Task GetViewerByUserName_ReturnsCachedViewer_OnSecondCall()
        {
            // Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            // Act
            var first = await viewerFeature.GetViewerByUserName("test");
            var second = await viewerFeature.GetViewerByUserName("test");

            // Assert
            Assert.Equal(first, second);
        }

        [Fact]
        public async Task GetViewerByUserName_CacheIsInvalidated_AfterSaveViewer()
        {
            // Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            // Prime the cache
            await viewerFeature.GetViewerByUserName("test");

            // Invalidate via SaveViewer (calls UpdateViewer internally)
            testViewer.Username = "test";
            await viewerFeature.SaveViewer(testViewer);

            // Act — should hit DB again after cache invalidation
            await viewerFeature.GetViewerByUserName("test");

            // Assert — DB queried twice: once before save, once after invalidation
            dbContext.Viewers.Received(2).Find(Arg.Any<System.Linq.Expressions.Expression<Func<Viewer, bool>>>());
        }

        [Fact]
        public async Task GetNameWithTitle_SecondCall_DoesNotHitDatabase()
        {
            // Arrange
            dbContext.Viewers.Find(x => true).ReturnsForAnyArgs(viewerQueryable);

            // Act
            await viewerFeature.GetNameWithTitle("test");
            await viewerFeature.GetNameWithTitle("test");

            // Assert — viewer lookup cached; DB only hit once across both calls
            dbContext.Viewers.Received(1).Find(Arg.Any<System.Linq.Expressions.Expression<Func<Viewer, bool>>>());
        }

    }
}
