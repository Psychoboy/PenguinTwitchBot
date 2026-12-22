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
using NSubstitute.ExceptionExtensions;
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
            var result = await viewerFeature.GetFollowerByUserIdAsync("test");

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
            var result = await viewerFeature.GetFollowerByUserIdAsync("test");

            //Assert
            Assert.Null(result);
        }

        [Fact]
        public async Task GetFollowerAsync_LooksUpWhoHasTheNameNow()
        {
            var testFollower = new Follower { UserId = "current", Username = "test" };
            twitchService.GetUserId("test").Returns("current");
            twitchService.GetUserFollow("current").Returns(testFollower);

            Assert.Equal(testFollower, await viewerFeature.GetFollowerAsync("test"));
        }

        [Fact]
        public async Task IsFollower_ShouldReturnFalse()
        {
            //Arrange
            var testFollower = new Follower { Username = "testfollower", DisplayName = "TestFollowerDisplay", FollowDate = DateTime.Now };
            twitchService.GetUserFollow("test").ReturnsNull();

            //Act
            var result = await viewerFeature.IsFollowerByUserId("test");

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
            var result = await viewerFeature.IsFollowerByUserId("test");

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

    
        private void UseViewerStore(List<Viewer> viewers)
        {
            dbContext.Viewers.Find(Arg.Any<System.Linq.Expressions.Expression<Func<Viewer, bool>>>())
                .Returns(ci =>
                {
                    var predicate = ci.Arg<System.Linq.Expressions.Expression<Func<Viewer, bool>>>().Compile();
                    return viewers.Where(predicate).ToList().BuildMockDbSet().AsQueryable();
                });
        }

        [Fact]
        public async Task UpdateModerators_WhenFetchFails_ChangesNothing()
        {
            twitchService.GetModerators().ReturnsNull();

            await viewerFeature.UpdateModerators();

            dbContext.Viewers.DidNotReceiveWithAnyArgs().Update(default!);
            await dbContext.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateRoles_NamesTheRolesTwitchCouldNotReturn()
        {
            twitchService.GetEditors().ReturnsNull();
            twitchService.GetModerators().ReturnsNull();
            twitchService.GetVips().ReturnsNull();
            twitchService.GetBroadcasterSubscriptionsSnapshotAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("offline"));

            Assert.Equal(["editors", "moderators", "VIPs", "subscribers"], await viewerFeature.UpdateRoles());
        }

        [Fact]
        public async Task UpdateEditors_WhenFetchFails_ChangesNothing()
        {
            twitchService.GetEditors().ReturnsNull();

            Assert.False(await viewerFeature.UpdateEditors());

            dbContext.Viewers.DidNotReceiveWithAnyArgs().Update(default!);
            await dbContext.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateModerators_FlagsCurrentAndClearsRemovedModerators()
        {
            var removed = new Viewer { UserId = "10", Username = "oldmod", isMod = true };
            var promoted = new Viewer { UserId = "11", Username = "newmod" };
            var editor = new Viewer { UserId = "12", Username = "editor", isEditor = true };
            UseViewerStore([removed, promoted, editor]);
            twitchService.GetModerators().Returns(
            [
                new PenguinTwitchBot.TwitchApi.Models.Moderation.Moderator("11", "newmod", "NewMod"),
                new PenguinTwitchBot.TwitchApi.Models.Moderation.Moderator("13", "brandnew", "BrandNew")
            ]);

            await viewerFeature.UpdateModerators();

            Assert.False(removed.isMod);
            Assert.True(promoted.isMod);
            Assert.True(editor.isEditor);
            Assert.False(editor.isMod);
            await dbContext.Viewers.Received(1).AddAsync(Arg.Is<Viewer>(v => v.UserId == "13" && v.isMod && v.Username == "brandnew"));
            await dbContext.Received(1).SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateVips_FlagsCurrentAndClearsRemovedVips()
        {
            var removed = new Viewer { UserId = "30", Username = "oldvip", isVip = true };
            var current = new Viewer { UserId = "31", Username = "vip" };
            UseViewerStore([removed, current]);
            twitchService.GetVips().Returns(
            [
                new PenguinTwitchBot.TwitchApi.Models.Channels.ChannelVip("31", "Vip", "vip")
            ]);

            await viewerFeature.UpdateVips();

            Assert.False(removed.isVip);
            Assert.True(current.isVip);
        }

        [Fact]
        public async Task UpdateVips_WhenFetchFails_ChangesNothing()
        {
            var vip = new Viewer { UserId = "30", Username = "vip", isVip = true };
            UseViewerStore([vip]);
            twitchService.GetVips().ReturnsNull();

            await viewerFeature.UpdateVips();

            Assert.True(vip.isVip);
            await dbContext.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateSubscribers_FlagsCurrentAndClearsLapsedSubs()
        {
            var lapsed = new Viewer { UserId = "40", Username = "lapsed", isSub = true };
            var current = new Viewer { UserId = "41", Username = "sub" };
            UseViewerStore([lapsed, current]);
            twitchService.GetBroadcasterSubscriptionsSnapshotAsync(Arg.Any<CancellationToken>()).Returns(
                new BroadcasterSubscriptionsSnapshot([new PenguinTwitchBot.TwitchApi.Models.Subscriptions.Subscription("41", "sub", "Sub")], 1, 1));

            await viewerFeature.UpdateSubscribers();

            Assert.False(lapsed.isSub);
            Assert.True(current.isSub);
        }

        [Fact]
        public async Task UpdateSubscribers_SkipsAPartialList()
        {
            var sub = new Viewer { UserId = "40", Username = "sub", isSub = true };
            UseViewerStore([sub]);
            twitchService.GetBroadcasterSubscriptionsSnapshotAsync(Arg.Any<CancellationToken>()).Returns(
                new BroadcasterSubscriptionsSnapshot([new PenguinTwitchBot.TwitchApi.Models.Subscriptions.Subscription("41", "other", "Other")], 50, 50));

            await viewerFeature.UpdateSubscribers();

            Assert.True(sub.isSub);
            await dbContext.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateSubscribers_WhenFetchFails_ChangesNothing()
        {
            var sub = new Viewer { UserId = "40", Username = "sub", isSub = true };
            UseViewerStore([sub]);
            twitchService.GetBroadcasterSubscriptionsSnapshotAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("Failed to refresh token"));

            await viewerFeature.UpdateSubscribers();

            Assert.True(sub.isSub);
            await dbContext.DidNotReceive().SaveChangesAsync();
        }

        [Fact]
        public async Task UpdateEditors_ClearsRemovedEditorsByUserId()
        {
            var removed = new Viewer { UserId = "20", Username = "oldeditor", isEditor = true };
            var kept = new Viewer { UserId = "21", Username = "renamed", isEditor = true };
            UseViewerStore([removed, kept]);
            twitchService.GetEditors().Returns(
            [
                new PenguinTwitchBot.TwitchApi.Models.Channels.ChannelEditor("21", "NewName", "newname", DateTime.UtcNow)
            ]);

            await viewerFeature.UpdateEditors();

            Assert.False(removed.isEditor);
            Assert.True(kept.isEditor);
        }
    }
}
