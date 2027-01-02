using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Models;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Test.Helpers;
using PenguinTwitchBot.TwitchApi.Models.Subscriptions;

namespace PenguinTwitchBot.Test.Bot.Commands.Features
{
    public sealed class ViewerNameHistoryTests : IDisposable
    {
        private static readonly DateTime Renamed = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private readonly SqliteServices _services = new();
        private readonly ViewerFeature _feature;
        private readonly ChatHistory _chatHistory;
        private readonly IServiceBackbone _backbone = Substitute.For<IServiceBackbone>();

        public ViewerNameHistoryTests()
        {
            var dispatcher = Substitute.For<PenguinTwitchBot.Application.Notifications.IPenguinDispatcher>();
            _feature = new ViewerFeature(NullLogger<ViewerFeature>.Instance, _backbone,
                Substitute.For<ITwitchService>(), _services.Scopes, dispatcher, Substitute.For<ICommandHandler>());
            _chatHistory = new ChatHistory(_services.Scopes, Substitute.For<IServiceBackbone>(), Substitute.For<ICommandHandler>(),
                Substitute.For<ITwitchService>(), Substitute.For<IFeatureRuntimeCoordinator>(),
                Substitute.For<IChatHistoryRetentionSettingsService>(), dispatcher, NullLogger<ChatHistory>.Instance);
        }

        public void Dispose() => _services.Dispose();

        private static Viewer StoredViewer(string displayName = "OldName") =>
            new() { Id = Guid.CreateVersion7(), UserId = "1", Username = "oldname", DisplayName = displayName };

        private static ChatMessageEventArgs Chat(string displayName) =>
            new() { UserId = "1", Name = displayName.ToLowerInvariant(), DisplayName = displayName, Message = "hi" };

        private static ViewerNameChange Change(string from, string to, DateTime at) => new()
        {
            UserId = "1", OldUsername = from, NewUsername = to, OldDisplayName = from, NewDisplayName = to, ChangedAt = at
        };

        private static ViewerChatHistory Message(string username, string message, DateTime at) =>
            new() { Username = username, DisplayName = username, Message = message, CreatedAt = at };

        [Fact]
        public async Task ChatUnderNewUsername_RecordsChangeAndUpdatesViewer()
        {
            await _services.AddAsync(StoredViewer());

            await _feature.OnChatMessage(Chat("NewName"));

            var change = Assert.Single(await _feature.GetNameHistory("1"));
            Assert.Equal(("oldname", "newname", "OldName", "NewName"),
                (change.OldUsername, change.NewUsername, change.OldDisplayName, change.NewDisplayName));
            Assert.Equal("newname", (await _feature.GetViewerByUserId("1"))!.Username);
        }

        [Fact]
        public async Task CapitalizationOnlyChange_IsRecorded()
        {
            await _services.AddAsync(StoredViewer());

            await _feature.OnChatMessage(Chat("OLDname"));

            var change = Assert.Single(await _feature.GetNameHistory("1"));
            Assert.Equal(change.OldUsername, change.NewUsername);
            Assert.Equal("OLDname", change.NewDisplayName);
        }

        [Theory]
        [InlineData("OldName")]
        [InlineData("")]
        public async Task SameOrPreviouslyBlankName_RecordsNothing(string storedDisplayName)
        {
            await _services.AddAsync(StoredViewer(storedDisplayName));

            await _feature.OnChatMessage(Chat("OldName"));

            Assert.Empty(await _feature.GetNameHistory("1"));
        }

        [Fact]
        public async Task NewViewer_RecordsNothing()
        {
            await _feature.OnChatMessage(Chat("Someone"));

            Assert.NotNull(await _feature.GetViewerByUserId("1"));
            Assert.Empty(await _feature.GetNameHistory("1"));
        }

        [Fact]
        public async Task SavesStartedBeforeEitherFinished_RecordOneChange()
        {
            await _services.AddAsync(StoredViewer());
            var first = (await _feature.GetViewerByUserId("1"))!;
            var second = (await _feature.GetViewerByUserId("1"))!;
            first.Username = second.Username = "newname";

            await Task.WhenAll(_feature.SaveViewer(first), _feature.SaveViewer(second));

            Assert.Single(await _feature.GetNameHistory("1"));
        }

        [Fact]
        public async Task Rename_EvictsCachedViewerUnderOldName()
        {
            await _services.AddAsync(StoredViewer());
            Assert.NotNull(await _feature.GetViewerByUserName("oldname"));

            await _feature.OnChatMessage(Chat("NewName"));

            Assert.Null(await _feature.GetViewerByUserName("oldname"));
        }

        [Fact]
        public async Task SearchPreviousNames_FindsCurrentViewerOnce()
        {
            var viewer = StoredViewer();
            viewer.Username = "current";
            await _services.AddAsync(viewer, Change("oldname", "oldname2", Renamed), Change("oldname2", "current", Renamed.AddDays(1)));

            var match = Assert.Single(await _feature.SearchPreviousNames("OldN"));

            Assert.Equal("current", match.Viewer.Username);
            Assert.Equal("oldname2", match.PreviousName);
        }

        [Fact]
        public async Task SubscriberSync_RecordsRename()
        {
            await _services.AddAsync(StoredViewer());
            var twitch = Substitute.For<ITwitchService>();
            twitch.GetBroadcasterSubscriptionsSnapshotAsync(Arg.Any<CancellationToken>())
                .Returns(new BroadcasterSubscriptionsSnapshot([new Subscription("1", "newname", "NewName", Tier: "1000")], 1, 1));
            using var tracker = new SubscriptionTracker(NullLogger<SubscriptionTracker>.Instance, _services.Scopes, twitch);

            await tracker.SyncSubscribersFromTwitchAsync();

            var change = Assert.Single(await _feature.GetNameHistory("1"));
            Assert.Equal(("oldname", "newname"), (change.OldUsername, change.NewUsername));
        }

        [Fact]
        public async Task SubscriberSyncAndChat_WithSameRename_RecordOneChange()
        {
            await _services.AddAsync(StoredViewer());
            var twitch = Substitute.For<ITwitchService>();
            twitch.GetBroadcasterSubscriptionsSnapshotAsync(Arg.Any<CancellationToken>())
                .Returns(new BroadcasterSubscriptionsSnapshot([new Subscription("1", "newname", "NewName", Tier: "1000")], 1, 1));
            using var tracker = new SubscriptionTracker(NullLogger<SubscriptionTracker>.Instance, _services.Scopes, twitch);

            // Chat commits the rename after the sync has loaded the old name but before it can save.
            Task sync;
            using (await ViewerSaveLocks.AcquireAsync("1"))
            {
                sync = tracker.SyncSubscribersFromTwitchAsync();
                await Task.WhenAny(sync, Task.Delay(300));
                Assert.False(sync.IsCompleted);
                var renamed = (await _feature.GetViewerByUserId("1"))!;
                await _services.QueryAsync(async db =>
                {
                    renamed.Username = "newname";
                    renamed.DisplayName = "NewName";
                    db.Add(Change("oldname", "newname", Renamed));
                    db.Update(renamed);
                    return await db.SaveChangesAsync();
                });
            }
            await sync.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Single(await _feature.GetNameHistory("1"));
        }

        [Fact]
        public async Task SubscriptionEvent_RecordsUsernameAndDisplayNameTogether()
        {
            await _services.AddAsync(StoredViewer());

            _backbone.SubscriptionEvent += Raise.Event<PenguinTwitchBot.TwitchApi.EventSub.AsyncEventHandler<SubscriptionEventArgs>>(
                this, new SubscriptionEventArgs { UserId = "1", Name = "newname", DisplayName = "NewName" });
            await WaitUntil(async () => (await _feature.GetViewerByUserId("1"))!.isSub);
            await _feature.OnChatMessage(Chat("NewName"));

            var change = Assert.Single(await _feature.GetNameHistory("1"));
            Assert.Equal(("oldname", "newname"), (change.OldUsername, change.NewUsername));
        }

        [Fact]
        public async Task SubscriptionEndWaitingOnRename_KeepsNewName()
        {
            var stored = StoredViewer();
            stored.isSub = true;
            await _services.AddAsync(stored);

            Task unsubscribe;
            using (await ViewerSaveLocks.AcquireAsync("1"))
            {
                // Raise.Event waits for the handler, which needs the lock held here.
                unsubscribe = Task.Run(() => _backbone.SubscriptionEndEvent += Raise.Event<PenguinTwitchBot.TwitchApi.EventSub.AsyncEventHandler<SubscriptionEndEventArgs>>(
                    this, new SubscriptionEndEventArgs { UserId = "1", Name = "oldname" }));
                await Task.Delay(300);
                await _services.QueryAsync(db => db.Viewers.ExecuteUpdateAsync(x => x
                    .SetProperty(v => v.Username, "newname").SetProperty(v => v.DisplayName, "NewName")));
            }
            await unsubscribe.WaitAsync(TimeSpan.FromSeconds(10));
            await WaitUntil(async () => !(await _feature.GetViewerByUserId("1"))!.isSub);

            Assert.Equal("newname", (await _feature.GetViewerByUserId("1"))!.Username);
            Assert.Empty(await _feature.GetNameHistory("1"));
        }

        private static async Task WaitUntil(Func<Task<bool>> condition)
        {
            for (var i = 0; i < 100 && !await condition(); i++) await Task.Delay(50);
            Assert.True(await condition());
        }

        [Fact]
        public async Task ChatHistory_IncludesOldNameOnlyUntilTheChange()
        {
            await _services.AddAsync(
                Change("oldname", "newname", Renamed),
                Message("oldname", "before", Renamed.AddHours(-2)),
                Message("oldname", "!command", Renamed.AddHours(-1)),
                Message("oldname", "someone else", Renamed.AddHours(1)),
                Message("newname", "after", Renamed.AddHours(2)));

            var all = await _chatHistory.GetViewerChatMessages("1", new PaginationFilter { Page = 0, Count = 25, Filter = "newname" }, true);
            var page2 = await _chatHistory.GetViewerChatMessages("1", new PaginationFilter { Page = 1, Count = 1, Filter = "newname" }, false);

            Assert.Equal(["after", "!command", "before"], all.Data.Select(x => x.Message));
            Assert.Equal(3, all.TotalItems);
            Assert.Equal("before", Assert.Single(page2.Data).Message);
            Assert.Equal(2, page2.TotalItems);
        }

        [Fact]
        public async Task ChatHistory_RenamedBack_HasNoDuplicates()
        {
            await _services.AddAsync(
                Change("first", "second", Renamed),
                Change("second", "first", Renamed.AddDays(1)),
                Message("first", "one", Renamed.AddHours(-1)),
                Message("second", "two", Renamed.AddHours(1)),
                Message("first", "three", Renamed.AddDays(2)));

            var result = await _chatHistory.GetViewerChatMessages("1", new PaginationFilter { Page = 0, Count = 25, Filter = "first" }, true);

            Assert.Equal(["three", "two", "one"], result.Data.Select(x => x.Message));
            Assert.Equal(3, result.TotalItems);
        }
    }
}
