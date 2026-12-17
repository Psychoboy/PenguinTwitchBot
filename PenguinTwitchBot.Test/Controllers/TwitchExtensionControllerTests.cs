using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Alias;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Controllers;
using PenguinTwitchBot.Services;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Points;
using Xunit;

using Microsoft.AspNetCore.Mvc.Filters;
using PenguinTwitchBot.Services.WebSessions;
using System.Net;
using PenguinTwitchBot.Bot.Commands.Games.Starship;

namespace PenguinTwitchBot.Test.Controllers;

public class TwitchExtensionControllerTests
{
    private readonly IFishingService _fishingService = Substitute.For<IFishingService>();
    private readonly IFishingShopService _fishingShopService = Substitute.For<IFishingShopService>();
    private readonly IFishingInventoryService _fishingInventoryService = Substitute.For<IFishingInventoryService>();
    private readonly IGiveawayFeature _giveawayFeature = Substitute.For<IGiveawayFeature>();
    private readonly IPointsSystem _pointsSystem = Substitute.For<IPointsSystem>();
    private readonly ICommandHandler _commandHandler = Substitute.For<ICommandHandler>();
    private readonly IActionCommandService _actionCommandService = Substitute.For<IActionCommandService>();
    private readonly IAlias _aliases = Substitute.For<IAlias>();
    private readonly IFeatureRuntimeCoordinator _featureCoordinator = Substitute.For<IFeatureRuntimeCoordinator>();
    private readonly IViewerFeature _viewerFeature = Substitute.For<IViewerFeature>();
    private readonly ITwitchService _twitchService = Substitute.For<ITwitchService>();
    private readonly IIpLog _ipLog = Substitute.For<IIpLog>();
    private readonly IConfiguration _configuration = Substitute.For<IConfiguration>();
    private readonly ILogger<TwitchExtensionController> _logger = Substitute.For<ILogger<TwitchExtensionController>>();

    private static readonly string TestSecretBase64 = Convert.ToBase64String(new byte[32] {
        1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16,
        17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32
    });

    public TwitchExtensionControllerTests()
    {
        _configuration["TwitchExtension:Secret"].Returns(TestSecretBase64);
    }

    private TwitchExtensionController CreateController(
        string? authHeader = null,
        IStarshipExpeditionService? starshipExpeditionService = null,
        ITwitchExtensionTrackingService? trackingService = null,
        IActionManagementService? actionManagementService = null)
    {
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        var leaderboards = new Leaderboards(scopeFactory);

        var controller = new TwitchExtensionController(
            _fishingService,
            _fishingShopService,
            _fishingInventoryService,
            _giveawayFeature,
            _pointsSystem,
            leaderboards,
            _commandHandler,
            _actionCommandService,
            _aliases,
            _featureCoordinator,
            _viewerFeature,
            _twitchService,
            _ipLog,
            _configuration,
            _logger,
            starshipExpeditionService,
            trackingService,
            actionManagementService);

        var httpContext = new DefaultHttpContext();
        if (!string.IsNullOrWhiteSpace(authHeader))
        {
            httpContext.Request.Headers["Authorization"] = authHeader;
        }

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext,
            RouteData = new Microsoft.AspNetCore.Routing.RouteData(),
            ActionDescriptor = new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor()
        };

        return controller;
    }

    private static string GenerateTestJwt(string channelId, string? userId = null, string? secretBase64 = null, DateTime? expires = null)
    {
        var handler = new JwtSecurityTokenHandler();
        var claims = new List<Claim>
        {
            new("channel_id", channelId),
            new("opaque_user_id", "U" + (userId ?? "anon12345")),
            new("role", "viewer")
        };
        if (!string.IsNullOrWhiteSpace(userId))
        {
            claims.Add(new("user_id", userId));
        }

        SigningCredentials? credentials = null;
        var keyToUse = secretBase64 ?? TestSecretBase64;
        if (!string.IsNullOrWhiteSpace(keyToUse) && !string.Equals(keyToUse, "unsigned", StringComparison.OrdinalIgnoreCase))
        {
            var keyBytes = Convert.FromBase64String(keyToUse);
            credentials = new SigningCredentials(new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256);
        }

        var exp = expires ?? DateTime.UtcNow.AddMinutes(30);
        var notBefore = expires != null ? expires.Value.AddMinutes(-5) : DateTime.UtcNow.AddMinutes(-5);
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            NotBefore = notBefore,
            IssuedAt = notBefore,
            Expires = exp,
            SigningCredentials = credentials
        };

        var token = handler.CreateToken(tokenDescriptor);
        return handler.WriteToken(token);
    }

    [Fact]
    public void GetFeatures_ReturnsLiveCoordinatorStatuses()
    {
        _featureCoordinator.IsEnabled(FeatureKeys.Fishing).Returns(true);
        _featureCoordinator.IsEnabled(FeatureKeys.GiveawayFeature).Returns(false);
        _featureCoordinator.IsEnabled(FeatureKeys.PointsSystem).Returns(true);

        var controller = CreateController();
        var result = controller.GetFeatures();

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ExtensionFeaturesResponse>(ok.Value);

        Assert.True(response.Fishing);
        Assert.False(response.Giveaway);
        Assert.True(response.Points);
        Assert.True(response.Leaderboards);
        Assert.True(response.Commands);
    }

    [Fact]
    public async Task GetGiveaway_ReturnsPublicInformation_WithoutAuthentication()
    {
        _giveawayFeature.IsClosed().Returns(false);
        _giveawayFeature.GetPrize().Returns("Epic Gaming Mouse");
        _giveawayFeature.GetImageUrl().Returns("https://example.com/mouse.png");
        _giveawayFeature.GetPointsPerEntry().Returns(100);
        _giveawayFeature.GetRules().Returns("Must be in chat.");
        _giveawayFeature.GetPrizeAdditionalDetails().Returns("Ships worldwide.");
        _giveawayFeature.GetEntrantsCount().Returns(42);
        _giveawayFeature.GetEntriesCount().Returns(150);

        var controller = CreateController();
        var result = await controller.GetGiveaway();

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ExtensionGiveawayResponse>(ok.Value);

        Assert.False(response.IsClosed);
        Assert.Equal("Epic Gaming Mouse", response.Prize);
        Assert.Equal("https://example.com/mouse.png", response.ImageUrl);
        Assert.Equal(100, response.PointsPerEntry);
        Assert.Equal(42, response.EntrantsCount);
        Assert.Equal(150, response.EntriesCount);
    }

    [Fact]
    public async Task GetGiveaway_ResolvesRelativeImageUrl_ToAbsoluteUrl()
    {
        _giveawayFeature.IsClosed().Returns(false);
        _giveawayFeature.GetPrize().Returns("Keyboard");
        _giveawayFeature.GetImageUrl().Returns("/media/uploads/keyboard.png");
        _giveawayFeature.GetPointsPerEntry().Returns(50);
        _giveawayFeature.GetRules().Returns(string.Empty);
        _giveawayFeature.GetPrizeAdditionalDetails().Returns(string.Empty);

        var controller = CreateController();
        controller.ControllerContext.HttpContext.Request.Scheme = "https";
        controller.ControllerContext.HttpContext.Request.Host = new Microsoft.AspNetCore.Http.HostString("bot.example.com");

        var result = await controller.GetGiveaway();

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ExtensionGiveawayResponse>(ok.Value);
        Assert.Equal("https://bot.example.com/media/uploads/keyboard.png", response.ImageUrl);
    }

    [Fact]
    public async Task GetGiveaway_LeavesProtocolRelativeImageUrl_Unchanged()
    {
        _giveawayFeature.IsClosed().Returns(false);
        _giveawayFeature.GetPrize().Returns("Keyboard");
        _giveawayFeature.GetImageUrl().Returns("//cdn.example.com/keyboard.png");
        _giveawayFeature.GetPointsPerEntry().Returns(50);
        _giveawayFeature.GetRules().Returns(string.Empty);
        _giveawayFeature.GetPrizeAdditionalDetails().Returns(string.Empty);

        var controller = CreateController();
        controller.ControllerContext.HttpContext.Request.Scheme = "https";
        controller.ControllerContext.HttpContext.Request.Host = new Microsoft.AspNetCore.Http.HostString("bot.example.com");

        var result = await controller.GetGiveaway();

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ExtensionGiveawayResponse>(ok.Value);
        Assert.Equal("//cdn.example.com/keyboard.png", response.ImageUrl);
    }

    [Fact]
    public async Task GetGiveawayViewer_ReturnsUnauthorized_WhenAuthHeaderIsMissing()
    {
        var controller = CreateController(authHeader: null);
        var result = await controller.GetGiveawayViewer();

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetGiveawayViewer_ReturnsUnauthorized_WhenTokenIsUnsigned()
    {
        var jwt = GenerateTestJwt("12345", "67890", secretBase64: "unsigned");
        var controller = CreateController(authHeader: $"Bearer {jwt}");

        var result = await controller.GetGiveawayViewer();

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetGiveawayViewer_ReturnsUnauthorized_WhenSignatureIsWrong()
    {
        var wrongSecret = Convert.ToBase64String(new byte[32] {
            99, 98, 97, 96, 95, 94, 93, 92, 91, 90, 89, 88, 87, 86, 85, 84,
            83, 82, 81, 80, 79, 78, 77, 76, 75, 74, 73, 72, 71, 70, 69, 68
        });
        var jwt = GenerateTestJwt("12345", "67890", secretBase64: wrongSecret);
        var controller = CreateController(authHeader: $"Bearer {jwt}");

        var result = await controller.GetGiveawayViewer();

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetGiveawayViewer_ReturnsUnauthorized_WhenTokenIsExpired()
    {
        var jwt = GenerateTestJwt("12345", "67890", expires: DateTime.UtcNow.AddMinutes(-10));
        var controller = CreateController(authHeader: $"Bearer {jwt}");

        var result = await controller.GetGiveawayViewer();

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetGiveawayViewer_ReturnsViewerBalance_WhenAuthenticated()
    {
        var jwt = GenerateTestJwt("12345", "67890");
        var controller = CreateController(authHeader: $"Bearer {jwt}");

        var viewer = new Viewer { Id = Guid.CreateVersion7(), UserId = "67890", Username = "luckyviewer", DisplayName = "LuckyViewer" };
        _viewerFeature.GetViewerByUserId("67890").Returns(viewer);
        _giveawayFeature.GetPointsPerEntry().Returns(50);
        _pointsSystem.GetUserPointsByUsernameAndGame("luckyviewer", "GiveawayFeature")
            .Returns(new UserPoints { Points = 250 });
        _giveawayFeature.GetEntriesCountByUserId("67890").Returns(2);

        var result = await controller.GetGiveawayViewer();

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ExtensionGiveawayViewerResponse>(ok.Value);

        Assert.Equal("LuckyViewer", response.Username);
        Assert.Equal(250, response.UserTickets);
        Assert.Equal(2, response.UserEntries);
        Assert.Equal(50, response.PointsPerEntry);
        Assert.Equal(5, response.MaxAffordableEntries); // 250 / 50 = 5
    }

    [Fact]
    public async Task GetGiveawayViewer_ReturnsZeroBalance_WhenViewerIdentityNotShared()
    {
        var jwt = GenerateTestJwt("12345", userId: null);
        var controller = CreateController(authHeader: $"Bearer {jwt}");
        _giveawayFeature.GetPointsPerEntry().Returns(50);

        var result = await controller.GetGiveawayViewer();

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ExtensionGiveawayViewerResponse>(ok.Value);

        Assert.Equal(string.Empty, response.Username);
        Assert.Equal(0, response.UserTickets);
        Assert.Equal(0, response.UserEntries);
        Assert.Equal(50, response.PointsPerEntry);
        Assert.Equal(0, response.MaxAffordableEntries);
    }

    [Fact]
    public async Task GetFishingViewer_ReturnsEmptyInventory_WhenViewerIdentityNotShared()
    {
        var jwt = GenerateTestJwt("12345", userId: null);
        var controller = CreateController(authHeader: $"Bearer {jwt}");

        var result = await controller.GetFishingViewer();

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ExtensionFishingViewerResponse>(ok.Value);

        Assert.Equal(string.Empty, response.Username);
        Assert.Equal(0, response.TotalGold);
        Assert.Empty(response.Items);
    }

    [Fact]
    public async Task GetFishingStore_ReturnsShopItemsList()
    {
        var items = new List<FishingShopItem>
        {
            new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Carbon Rod",
                Description = "Light and durable",
                Cost = 150,
                EquipmentSlot = EquipmentSlot.Rod,
                BoostType = FishingBoostType.GeneralRarityBoost,
                BoostAmount = 15.0,
                MaxUses = -1,
                MaxDurability = 100
            }
        };

        _fishingShopService.GetAllShopItems().Returns(items);

        var controller = CreateController();
        var result = await controller.GetFishingStore();

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<List<ExtensionFishingShopItemResponse>>(ok.Value);

        Assert.Single(response);
        Assert.Equal("Carbon Rod", response[0].Name);
        Assert.Equal(150, response[0].Cost);
        Assert.Equal("Rod", response[0].EquipmentSlot);
    }

    [Fact]
    public async Task GetCommands_OnlyReturnsCommandsBelowModeratorRank()
    {
        var defaultCmds = new List<DefaultCommand>
        {
            new() { CustomCommandName = "fish", MinimumRank = Rank.Viewer, Disabled = false, ExcludeFromUi = false, Description = "Go fishing" },
            new() { CustomCommandName = "ban", MinimumRank = Rank.Moderator, Disabled = false, ExcludeFromUi = false, Description = "Ban a user" },
            new() { CustomCommandName = "restart", MinimumRank = Rank.Streamer, Disabled = false, ExcludeFromUi = false, Description = "Restart bot" }
        };

        _commandHandler.GetDefaultCommandsFromDb().Returns(defaultCmds);
        _pointsSystem.GetPointTypes().Returns(new List<PointType>());
        _actionCommandService.GetAllAsync().Returns(new List<ActionCommand>());
        _commandHandler.GetExternalCommands().Returns(new List<ExternalCommands>());

        var controller = CreateController();
        var result = await controller.GetCommands();

        var ok = Assert.IsType<OkObjectResult>(result);
        var list = Assert.IsType<List<ExtensionCommandResponse>>(ok.Value);

        Assert.Single(list);
        Assert.Equal("!fish", list[0].Command);
        Assert.Equal("Viewer", list[0].Rank);
        Assert.DoesNotContain(list, c => c.Command == "!ban");
        Assert.DoesNotContain(list, c => c.Command == "!restart");
    }

    [Fact]
    public async Task EquipFishingItem_CallsInventoryService_WhenAuthorized()
    {
        var jwt = GenerateTestJwt("12345", "67890");
        var controller = CreateController(authHeader: $"Bearer {jwt}");
        var boostId = Guid.CreateVersion7();

        var result = await controller.EquipFishingItem(new ExtensionEquipItemRequest(boostId));

        var ok = Assert.IsType<OkObjectResult>(result);
        await _fishingInventoryService.Received(1).EquipItem("67890", boostId);
    }

    [Fact]
    public async Task UnequipFishingItem_CallsInventoryService_WhenAuthorized()
    {
        var jwt = GenerateTestJwt("12345", "67890");
        var controller = CreateController(authHeader: $"Bearer {jwt}");
        var boostId = Guid.CreateVersion7();

        var result = await controller.UnequipFishingItem(new ExtensionEquipItemRequest(boostId));

        var ok = Assert.IsType<OkObjectResult>(result);
        await _fishingInventoryService.Received(1).UnequipItem("67890", boostId);
    }

    [Fact]
    public async Task RepairFishingItem_CallsInventoryService_WhenAuthorized()
    {
        var jwt = GenerateTestJwt("12345", "67890");
        var controller = CreateController(authHeader: $"Bearer {jwt}");
        var boostId = Guid.CreateVersion7();
        _viewerFeature.GetViewerByUserId("67890").Returns(new Viewer { UserId = "67890", Username = "coolangler", DisplayName = "CoolAngler" });
        _fishingInventoryService.RepairItem("67890", boostId, username: "coolangler").Returns(150);

        var result = await controller.RepairFishingItem(new ExtensionRepairItemRequest(boostId));

        var ok = Assert.IsType<OkObjectResult>(result);
        await _fishingInventoryService.Received(1).RepairItem("67890", boostId, username: "coolangler");
    }

    [Fact]
    public async Task OnActionExecutionAsync_LogsInteraction_WhenUserIsAuthenticatedAndNotCached()
    {
        var jwt = GenerateTestJwt("12345", "67890");
        var controller = CreateController(authHeader: $"Bearer {jwt}");
        controller.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.100");

        _ipLog.IsInteractionCached("67890", "192.168.1.100").Returns(false);
        _viewerFeature.GetViewerByUserId("67890").Returns(new Viewer { UserId = "67890", Username = "cooluser" });

        var executed = false;
        var actionExecutingContext = new ActionExecutingContext(
            controller.ControllerContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller);

        await controller.OnActionExecutionAsync(actionExecutingContext, () =>
        {
            executed = true;
            return Task.FromResult(new ActionExecutedContext(controller.ControllerContext, new List<IFilterMetadata>(), controller));
        });

        if (controller.LastTrackingTask != null)
        {
            await controller.LastTrackingTask;
        }

        Assert.True(executed);
        await _ipLog.Received(1).LogInteractionAsync("cooluser", "67890", "192.168.1.100");
    }

    [Fact]
    public async Task OnActionExecutionAsync_SkipsDbLogging_WhenUserInteractionIsAlreadyCached()
    {
        var jwt = GenerateTestJwt("12345", "67890");
        var controller = CreateController(authHeader: $"Bearer {jwt}");
        controller.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.100");

        _ipLog.IsInteractionCached("67890", "192.168.1.100").Returns(true);

        var executed = false;
        var actionExecutingContext = new ActionExecutingContext(
            controller.ControllerContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller);

        await controller.OnActionExecutionAsync(actionExecutingContext, () =>
        {
            executed = true;
            return Task.FromResult(new ActionExecutedContext(controller.ControllerContext, new List<IFilterMetadata>(), controller));
        });

        Assert.True(executed);
        await _viewerFeature.DidNotReceive().GetViewerByUserId(Arg.Any<string>());
        await _ipLog.DidNotReceive().LogInteractionAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task OnActionExecutionAsync_DoesNotLog_WhenUserIsAnonymous()
    {
        var controller = CreateController(authHeader: null);
        controller.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.100");

        var executed = false;
        var actionExecutingContext = new ActionExecutingContext(
            controller.ControllerContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller);

        await controller.OnActionExecutionAsync(actionExecutingContext, () =>
        {
            executed = true;
            return Task.FromResult(new ActionExecutedContext(controller.ControllerContext, new List<IFilterMetadata>(), controller));
        });

        Assert.True(executed);
        await _ipLog.DidNotReceive().LogInteractionAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan?>());
    }

    [Fact]
    public void TwitchExtensionController_ActionModel_DoesNotThrowParameterBindingException()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMvcCore().AddApplicationPart(typeof(TwitchExtensionController).Assembly);
        var provider = services.BuildServiceProvider();

        var descriptorProvider = provider.GetRequiredService<Microsoft.AspNetCore.Mvc.Infrastructure.IActionDescriptorCollectionProvider>();
        var descriptors = descriptorProvider.ActionDescriptors;

        var extensionEndpoints = descriptors.Items
            .OfType<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()
            .Where(x => x.ControllerTypeInfo == typeof(TwitchExtensionController))
            .ToList();

        Assert.NotEmpty(extensionEndpoints);
        Assert.DoesNotContain(extensionEndpoints, x => x.ActionName == nameof(TwitchExtensionController.OnActionExecutionAsync));
    }

    [Fact]
    public async Task GetStarshipViewer_ReturnsUnauthorized_WhenNoUserId()
    {
        var token = GenerateTestJwt("channel123", userId: null);
        var controller = CreateController($"Bearer {token}");

        var result = await controller.GetStarshipViewer();

        var unauthorized = Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.NotNull(unauthorized.Value);
    }

    [Fact]
    public async Task GetStarshipViewer_ReturnsViewerSnapshot_WhenAuthenticated()
    {
        var token = GenerateTestJwt("channel123", userId: "user456");
        var starshipService = Substitute.For<IStarshipExpeditionService>();
        var snapshot = new StarshipExpeditionSnapshot
        {
            Crew = [new StarshipCrewMemberSnapshot { UserId = "user456", UserName = "tester" }],
            CurrentEvent = new StarshipExpeditionEventSnapshot
            {
                Votes = [new StarshipEventVoteSnapshot { UserId = "user456", ChoiceId = "choice_a" }]
            }
        };
        starshipService.GetSnapshotAsync(Arg.Any<CancellationToken>()).Returns(snapshot);

        var controller = CreateController($"Bearer {token}", starshipService);

        var result = await controller.GetStarshipViewer();

        var ok = Assert.IsType<OkObjectResult>(result);
        var viewerResp = Assert.IsType<ExtensionStarshipViewerResponse>(ok.Value);
        Assert.True(viewerResp.HasJoined);
        Assert.True(viewerResp.HasVoted);
        Assert.Equal("choice_a", viewerResp.VotedChoiceId);
        Assert.False(viewerResp.HasPendingRisk);
    }

    [Fact]
    public async Task JoinStarshipCrew_ReturnsUnauthorized_WhenNoUserId()
    {
        var token = GenerateTestJwt("channel123", userId: null);
        var controller = CreateController($"Bearer {token}");

        var result = await controller.JoinStarshipCrew();

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task JoinStarshipCrew_ReturnsOk_WhenAuthenticated()
    {
        var token = GenerateTestJwt("channel123", userId: "user456");
        var starshipService = Substitute.For<IStarshipExpeditionService>();
        var snapshot = new StarshipExpeditionSnapshot
        {
            Crew = [new StarshipCrewMemberSnapshot { UserId = "user456", UserName = "tester" }]
        };
        starshipService.JoinCrewAsync(Arg.Any<PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs>(), Arg.Any<CancellationToken>())
            .Returns(snapshot);

        var controller = CreateController($"Bearer {token}", starshipService);

        var result = await controller.JoinStarshipCrew();

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public async Task VoteStarship_ReturnsUnauthorized_WhenNoUserId()
    {
        var token = GenerateTestJwt("channel123", userId: null);
        var controller = CreateController($"Bearer {token}");

        var result = await controller.VoteStarship(new ExtensionStarshipVoteRequest("choice_1"));

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task VoteStarship_ReturnsBadRequest_WhenChoiceIdIsEmpty()
    {
        var token = GenerateTestJwt("channel123", userId: "user456");
        var starshipService = Substitute.For<IStarshipExpeditionService>();
        var controller = CreateController($"Bearer {token}", starshipService);

        var result = await controller.VoteStarship(new ExtensionStarshipVoteRequest("   "));

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task VoteStarship_ReturnsOk_WhenVoteRecorded()
    {
        var token = GenerateTestJwt("channel123", userId: "user456");
        var starshipService = Substitute.For<IStarshipExpeditionService>();
        var snapshot = new StarshipExpeditionSnapshot();
        starshipService.VoteAsync(Arg.Any<PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs>(), "choice_1", Arg.Any<CancellationToken>())
            .Returns(snapshot);

        var controller = CreateController($"Bearer {token}", starshipService);

        var result = await controller.VoteStarship(new ExtensionStarshipVoteRequest("choice_1"));

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public async Task VoteStarship_ReturnsBadRequest_WhenDuplicateVote()
    {
        var token = GenerateTestJwt("channel123", userId: "user456");
        var starshipService = Substitute.For<IStarshipExpeditionService>();
        starshipService.VoteAsync(Arg.Any<PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs>(), "choice_1", Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StarshipExpeditionSnapshot>(new InvalidOperationException("Your choice for this event has already been recorded.")));

        var controller = CreateController($"Bearer {token}", starshipService);

        var result = await controller.VoteStarship(new ExtensionStarshipVoteRequest("choice_1"));

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task VoteStarship_ReturnsRequiresConfirmation_WhenRiskyActionPending()
    {
        var token = GenerateTestJwt("channel123", userId: "user456");
        var starshipService = Substitute.For<IStarshipExpeditionService>();
        var snapshot = new StarshipExpeditionSnapshot
        {
            CurrentEvent = new StarshipExpeditionEventSnapshot
            {
                PendingRiskConfirmations =
                [
                    new StarshipRiskConfirmationSnapshot
                    {
                        UserId = "user456",
                        ChoiceId = "choice_risky",
                        MaximumLoss = 100,
                        PointTypeName = "credits"
                    }
                ]
            }
        };
        starshipService.VoteAsync(Arg.Any<PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs>(), "choice_risky", Arg.Any<CancellationToken>())
            .Returns(snapshot);

        var controller = CreateController($"Bearer {token}", starshipService);

        var result = await controller.VoteStarship(new ExtensionStarshipVoteRequest("choice_risky", ConfirmRisk: false));

        var ok = Assert.IsType<OkObjectResult>(result);
        dynamic val = ok.Value!;
        Assert.True((bool)val.requiresConfirmation);
    }

    [Fact]
    public async Task VoteStarship_ConfirmsRisk_WhenConfirmRiskIsTrue()
    {
        var token = GenerateTestJwt("channel123", userId: "user456");
        var starshipService = Substitute.For<IStarshipExpeditionService>();
        var snapshot = new StarshipExpeditionSnapshot
        {
            CurrentEvent = new StarshipExpeditionEventSnapshot
            {
                PendingRiskConfirmations =
                [
                    new StarshipRiskConfirmationSnapshot
                    {
                        UserId = "user456",
                        ChoiceId = "choice_risky",
                        MaximumLoss = 100,
                        PointTypeName = "credits"
                    }
                ]
            }
        };
        starshipService.GetSnapshotAsync(Arg.Any<CancellationToken>()).Returns(snapshot);
        starshipService.ConfirmRiskActionAsync(Arg.Any<PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs>(), Arg.Any<CancellationToken>())
            .Returns(snapshot);

        var controller = CreateController($"Bearer {token}", starshipService);

        var result = await controller.VoteStarship(new ExtensionStarshipVoteRequest("choice_risky", ConfirmRisk: true));

        var ok = Assert.IsType<OkObjectResult>(result);
        dynamic val = ok.Value!;
        Assert.True((bool)val.confirmed);
        await starshipService.DidNotReceive().VoteAsync(Arg.Any<PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VoteStarship_ConfirmRisk_Fails_WhenChoiceMismatch()
    {
        var token = GenerateTestJwt("channel123", userId: "user456");
        var starshipService = Substitute.For<IStarshipExpeditionService>();
        var snapshot = new StarshipExpeditionSnapshot
        {
            CurrentEvent = new StarshipExpeditionEventSnapshot
            {
                PendingRiskConfirmations =
                [
                    new StarshipRiskConfirmationSnapshot
                    {
                        UserId = "user456",
                        ChoiceId = "choice_risky",
                        MaximumLoss = 100,
                        PointTypeName = "credits"
                    }
                ]
            }
        };
        starshipService.GetSnapshotAsync(Arg.Any<CancellationToken>()).Returns(snapshot);

        var controller = CreateController($"Bearer {token}", starshipService);

        var result = await controller.VoteStarship(new ExtensionStarshipVoteRequest("choice_different", ConfirmRisk: true));

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.NotNull(badRequest.Value);
        await starshipService.DidNotReceive().ConfirmRiskActionAsync(Arg.Any<PenguinTwitchBot.Bot.Events.Chat.CommandEventArgs>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnActionExecutionAsync_RecordsTelemetry_ForValidExtensionRequest()
    {
        var token = GenerateTestJwt("channel123", userId: "user789");
        var trackingService = Substitute.For<ITwitchExtensionTrackingService>();
        var controller = CreateController($"Bearer {token}", trackingService: trackingService);
        controller.HttpContext.Request.Method = "POST";
        controller.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.5");
        controller.ControllerContext.ActionDescriptor.ActionName = nameof(TwitchExtensionController.EnterGiveaway);

        var executingContext = new ActionExecutingContext(
            controller.ControllerContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller);

        await controller.OnActionExecutionAsync(executingContext, () =>
        {
            var executed = new ActionExecutedContext(
                controller.ControllerContext,
                new List<IFilterMetadata>(),
                controller)
            {
                Result = new OkObjectResult(new { ok = true })
            };
            return Task.FromResult(executed);
        });

        trackingService.Received(1).RecordRequest(
            Arg.Is<TwitchExtensionClaims>(c => c.UserId == "user789" && c.IsIdentityShared),
            "giveaway",
            "giveaway_enter",
            "POST",
            200,
            "203.0.113.5",
            "giveaway_enter",
            Arg.Any<Func<Task<string?>>?>());
        trackingService.DidNotReceive().RecordAuthFailure(Arg.Any<TwitchExtensionTokenFailureReason>());
    }

    [Fact]
    public async Task OnActionExecutionAsync_RecordsAuthFailure_WhenTokenMissing()
    {
        var trackingService = Substitute.For<ITwitchExtensionTrackingService>();
        var controller = CreateController(authHeader: null, trackingService: trackingService);
        controller.ControllerContext.ActionDescriptor.ActionName = nameof(TwitchExtensionController.GetFeatures);

        var executingContext = new ActionExecutingContext(
            controller.ControllerContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller);

        await controller.OnActionExecutionAsync(executingContext, () =>
        {
            var executed = new ActionExecutedContext(
                controller.ControllerContext,
                new List<IFilterMetadata>(),
                controller)
            {
                Result = new OkResult()
            };
            return Task.FromResult(executed);
        });

        trackingService.Received(1).RecordAuthFailure(TwitchExtensionTokenFailureReason.MissingHeader);
        trackingService.DidNotReceive().RecordRequest(
            Arg.Any<TwitchExtensionClaims>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<Func<Task<string?>>?>());
    }

    [Fact]
    public async Task GetCommands_ExcludesOffsiteLinkingCommands_AndKeepsTwitchAndNormalCommands()
    {
        var offsiteActionCmdId = Guid.NewGuid();
        var twitchLinkActionCmdId = Guid.NewGuid();
        var normalActionCmdId = Guid.NewGuid();

        _commandHandler.GetDefaultCommandsFromDb().Returns(
        [
            new DefaultCommand { Id = Guid.NewGuid(), CustomCommandName = "lurk", Category = "Community", Description = "Let chat know you are lurking." }
        ]);
        _pointsSystem.GetPointTypes().Returns([]);
        _actionCommandService.GetAllAsync().Returns(
        [
            new ActionCommand { Id = offsiteActionCmdId, CommandName = "hub", Category = "General", Description = "Community info" },
            new ActionCommand { Id = twitchLinkActionCmdId, CommandName = "clips", Category = "General", Description = "Watch clips at https://clips.twitch.tv/coolclip" },
            new ActionCommand { Id = normalActionCmdId, CommandName = "hug", Category = "Fun", Description = "Give someone a hug" },
            new ActionCommand { Id = Guid.NewGuid(), CommandName = "discord", Category = "General", Description = "Community chat" },
            new ActionCommand { Id = Guid.NewGuid(), CommandName = "promo", Category = "Socials", Description = "Check out cool stuff" }
        ]);
        _commandHandler.GetExternalCommands().Returns(
        [
            new ExternalCommands { Id = Guid.NewGuid(), CommandName = "guide", Category = "Info", Description = "Read the guide at https://example.com/guide" },
            new ExternalCommands { Id = Guid.NewGuid(), CommandName = "fish", Category = "Games", Description = "Go fishing!" }
        ]);

        var actionMgmt = Substitute.For<IActionManagementService>();
        actionMgmt.GetAllActionsAsync().Returns(
        [
            new ActionType
            {
                Id = Guid.NewGuid(),
                Name = "Hub Link",
                Enabled = true,
                Triggers = [new TriggerType { Type = TriggerTypes.Command, CommandId = offsiteActionCmdId, Name = "hub", Enabled = true }],
                SubActions = [new SendMessageType { Text = "Join us at https://discord.gg/penguins!", Enabled = true }]
            },
            new ActionType
            {
                Id = Guid.NewGuid(),
                Name = "Twitch Clips",
                Enabled = true,
                Triggers = [new TriggerType { Type = TriggerTypes.Command, CommandId = twitchLinkActionCmdId, Name = "clips", Enabled = true }],
                SubActions = [new SendMessageType { Text = "Check out https://www.twitch.tv/streamer/clips!", Enabled = true }]
            }
        ]);

        var controller = CreateController(actionManagementService: actionMgmt);

        var result = await controller.GetCommands();
        var ok = Assert.IsType<OkObjectResult>(result);
        var commands = Assert.IsType<List<ExtensionCommandResponse>>(ok.Value);

        var names = commands.Select(c => c.Command).ToList();
        Assert.Contains("!lurk", names);
        Assert.Contains("!clips", names);
        Assert.Contains("!hug", names);
        Assert.Contains("!fish", names);

        Assert.DoesNotContain("!hub", names);
        Assert.DoesNotContain("!discord", names);
        Assert.DoesNotContain("!promo", names);
        Assert.DoesNotContain("!guide", names);

        var catResult = await controller.GetCommandCategories();
        var catOk = Assert.IsType<OkObjectResult>(catResult);
        var categories = Assert.IsType<List<string>>(catOk.Value);
        Assert.DoesNotContain("Socials", categories);
    }

    [Theory]
    [InlineData("Check https://discord.gg/abc", true)]
    [InlineData("Visit www.example.com/shop", true)]
    [InlineData("Follow on youtu.be/xyz", true)]
    [InlineData("Spoofed https://twitch.tv@evil.com/phish", true)]
    [InlineData("Spoofed https://twitch.tv.evil.com/path", true)]
    [InlineData("Watch https://www.twitch.tv/channel and join discord.gg/abc", true)]
    [InlineData("Watch at https://www.twitch.tv/channel", false)]
    [InlineData("Watch at https://www.twitch.tv/videos?ref=discord.gg", false)]
    [InlineData("Amazon link https://www.amazon.com/dp/123", false)]
    [InlineData("Regular chat message without links", false)]
    public void ContainsOffsiteLink_DetectsOnlyNonTwitchAndNonAmazonLinks(string text, bool expected)
    {
        Assert.Equal(expected, TwitchExtensionController.ContainsOffsiteLink(text));
    }

    [Fact]
    public async Task GetCommands_KeepsExternalApiActionWithoutViewerOffsiteLinks_AndFollowsExecuteActionWithCycles()
    {
        var forecastCmdId = Guid.NewGuid();
        var indirectOffsiteCmdId = Guid.NewGuid();
        var cyclicSafeCmdId = Guid.NewGuid();

        var childOffsiteActionId = Guid.NewGuid();
        var cycleActionAId = Guid.NewGuid();
        var cycleActionBId = Guid.NewGuid();

        _commandHandler.GetDefaultCommandsFromDb().Returns([]);
        _pointsSystem.GetPointTypes().Returns([]);
        _commandHandler.GetExternalCommands().Returns([]);
        _actionCommandService.GetAllAsync().Returns(
        [
            new ActionCommand { Id = forecastCmdId, CommandName = "forecast", Category = "Utility", Description = "Shows local weather forecast" },
            new ActionCommand { Id = indirectOffsiteCmdId, CommandName = "community", Category = "General", Description = "Community info" },
            new ActionCommand { Id = cyclicSafeCmdId, CommandName = "pingloop", Category = "Fun", Description = "Safe cyclic action" }
        ]);

        var actionMgmt = Substitute.For<IActionManagementService>();
        actionMgmt.GetAllActionsAsync().Returns(
        [
            new ActionType
            {
                Id = Guid.NewGuid(),
                Name = "Forecast",
                Enabled = true,
                Triggers = [new TriggerType { Type = TriggerTypes.Command, CommandId = forecastCmdId, Name = "forecast", Enabled = true }],
                SubActions =
                [
                    new ExternalApiType { Text = "https://api.weather.gov/gridpoints/BOX/70,76/forecast", Enabled = true },
                    new SendMessageType { Text = "Today's weather: %api_response%", Enabled = true }
                ]
            },
            new ActionType
            {
                Id = Guid.NewGuid(),
                Name = "Community Wrapper",
                Enabled = true,
                Triggers = [new TriggerType { Type = TriggerTypes.Command, CommandId = indirectOffsiteCmdId, Name = "community", Enabled = true }],
                SubActions = [new ExecuteActionType { ActionId = childOffsiteActionId, Enabled = true }]
            },
            new ActionType
            {
                Id = childOffsiteActionId,
                Name = "Child Offsite Link (No Triggers)",
                Enabled = true,
                Triggers = [],
                SubActions = [new SendMessageType { Text = "Join https://discord.gg/penguins", Enabled = true }]
            },
            new ActionType
            {
                Id = cycleActionAId,
                Name = "Cycle A",
                Enabled = true,
                Triggers = [new TriggerType { Type = TriggerTypes.Command, CommandId = cyclicSafeCmdId, Name = "pingloop", Enabled = true }],
                SubActions =
                [
                    new SendMessageType { Text = "Pong!", Enabled = true },
                    new ExecuteActionType { ActionId = cycleActionBId, Enabled = true }
                ]
            },
            new ActionType
            {
                Id = cycleActionBId,
                Name = "Cycle B",
                Enabled = true,
                Triggers = [],
                SubActions = [new ExecuteActionType { ActionId = cycleActionAId, Enabled = true }]
            }
        ]);

        var controller = CreateController(actionManagementService: actionMgmt);
        var result = await controller.GetCommands();
        var ok = Assert.IsType<OkObjectResult>(result);
        var commands = Assert.IsType<List<ExtensionCommandResponse>>(ok.Value);
        var names = commands.Select(c => c.Command).ToList();

        Assert.Contains("!forecast", names);
        Assert.Contains("!pingloop", names);
        Assert.DoesNotContain("!community", names);
    }

    [Fact]
    public async Task GetCommands_OmitsActionCommands_WhenActionInspectionFails()
    {
        _commandHandler.GetDefaultCommandsFromDb().Returns(
        [
            new DefaultCommand { Id = Guid.NewGuid(), CustomCommandName = "lurk", Category = "Community", Description = "Lurk in chat" }
        ]);
        _pointsSystem.GetPointTypes().Returns([]);
        _commandHandler.GetExternalCommands().Returns([]);
        _actionCommandService.GetAllAsync().Returns(
        [
            new ActionCommand { Id = Guid.NewGuid(), CommandName = "hub", Category = "General", Description = "Community info" }
        ]);

        var actionMgmt = Substitute.For<IActionManagementService>();
        actionMgmt.GetAllActionsAsync().Returns(Task.FromException<List<ActionType>>(new InvalidOperationException("DB unavailable")));

        var controller = CreateController(actionManagementService: actionMgmt);
        var result = await controller.GetCommands();
        var ok = Assert.IsType<OkObjectResult>(result);
        var commands = Assert.IsType<List<ExtensionCommandResponse>>(ok.Value);
        var names = commands.Select(c => c.Command).ToList();

        Assert.Contains("!lurk", names);
        Assert.DoesNotContain("!hub", names);
    }
}

