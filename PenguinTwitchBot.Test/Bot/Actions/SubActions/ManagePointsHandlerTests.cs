using System.Collections.Concurrent;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Database.Bot.Models.Points;
using NSubstitute;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions;

public class ManagePointsHandlerTests
{
    private readonly IPointsSystem _pointsSystem = Substitute.For<IPointsSystem>();
    private readonly IViewerFeature _viewerFeature = Substitute.For<IViewerFeature>();
    private readonly ManagePointsHandler _handler;
    private readonly Guid _pointTypeId = Guid.CreateVersion7();

    public ManagePointsHandlerTests()
    {
        _handler = new ManagePointsHandler(_pointsSystem, _viewerFeature);
        _pointsSystem.GetPointTypeByName("Coins").Returns(new PointType { Id = _pointTypeId, Name = "Coins" });
        _viewerFeature.GetViewerByUserId("user-1").Returns(new Viewer { UserId = "user-1", Username = "viewer" });
    }

    [Fact]
    public async Task Add_ResolvesMathExpressionAndUsesTriggeringUser()
    {
        var subAction = new ManagePointsType
        {
            PointTypeName = "Coins",
            Operation = "Add",
            TargetUser = "%UserId%",
            Amount = "$math(%Score% * 2)$"
        };
        var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["UserId"] = "user-1",
            ["Score"] = "12"
        };
        _pointsSystem.AddPointsByUserId("user-1", _pointTypeId, 24).Returns(24);

        await _handler.ExecuteAsync(subAction, variables);

        await _pointsSystem.Received(1).AddPointsByUserId("user-1", _pointTypeId, 24);
    }

    [Theory]
    [InlineData("24.4", 24)]
    [InlineData("24.5", 25)]
    [InlineData("24.6", 25)]
    public async Task Add_RoundsFractionalAmounts(string amount, long expectedAmount)
    {
        var subAction = new ManagePointsType
        {
            PointTypeName = "Coins",
            Operation = "Add",
            TargetUser = "%UserId%",
            Amount = amount
        };
        var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["UserId"] = "user-1"
        };
        _pointsSystem.AddPointsByUserId("user-1", _pointTypeId, expectedAmount).Returns(expectedAmount);

        await _handler.ExecuteAsync(subAction, variables);

        await _pointsSystem.Received(1).AddPointsByUserId("user-1", _pointTypeId, expectedAmount);
        Assert.Equal(expectedAmount.ToString(), variables["ManagePointsAmount"]);
    }

    [Fact]
    public async Task Add_ReportsFailureWhenPointsSystemReturnsNonPositiveBalance()
    {
        var subAction = new ManagePointsType
        {
            PointTypeName = "Coins",
            Operation = "Add",
            TargetUser = "%UserId%",
            Amount = "5"
        };
        var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["UserId"] = "user-1"
        };
        _pointsSystem.AddPointsByUserId("user-1", _pointTypeId, 5).Returns(0);

        var exception = await _handler.ExecuteAsync(subAction, variables);
        Assert.Equal(SubActionOutcome.UserFacingFailure, exception.Outcome);

        Assert.Contains("Could not add 5 points to viewer.", exception.Message);
    }

    [Fact]
    public async Task Remove_ReportsInsufficientBalanceWithoutChangingPoints()
    {
        var subAction = new ManagePointsType
        {
            PointTypeName = "Coins",
            Operation = "Remove",
            TargetUser = "%UserId%",
            Amount = "15"
        };
        var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["UserId"] = "user-1"
        };
        _pointsSystem.RemovePointsFromUserByUserId("user-1", _pointTypeId, 15).Returns(false);

        var subResult = await _handler.ExecuteAsync(subAction, variables);
        Assert.Equal(SubActionOutcome.UserFacingFailure, subResult.Outcome);
    }

    [Fact]
    public async Task Set_AllowsZeroBalance()
    {
        var subAction = new ManagePointsType
        {
            PointTypeName = "Coins",
            Operation = "Set",
            TargetUser = "%UserId%",
            Amount = "0"
        };
        var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["UserId"] = "user-1"
        };

        await _handler.ExecuteAsync(subAction, variables);

        await _pointsSystem.Received(1).SetPointsByUserId("user-1", _pointTypeId, 0);
    }

    [Fact]
    public async Task AddActive_UsesSelectedPointTypeAndAmount()
    {
        var subAction = new ManagePointsType
        {
            PointTypeName = "Coins",
            Operation = "AddActive",
            Amount = "5"
        };
        var variables = new ConcurrentDictionary<string, string>();

        await _handler.ExecuteAsync(subAction, variables);

        await _pointsSystem.Received(1).AddPointsToActiveUsers(_pointTypeId, 5);
        Assert.Equal("5", variables["ManagePointsAmount"]);
    }

    [Fact]
    public async Task Add_RejectsNegativeAmount()
    {
        var subAction = new ManagePointsType
        {
            PointTypeName = "Coins",
            Operation = "Add",
            TargetUser = "%UserId%",
            Amount = "-1"
        };
        var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["UserId"] = "user-1"
        };

        var subResult = await _handler.ExecuteAsync(subAction, variables);
        Assert.Equal(SubActionOutcome.UserFacingFailure, subResult.Outcome);
        await _pointsSystem.DidNotReceive().AddPointsByUserId(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<long>());
    }

    [Theory]
    [InlineData("Add")]
    [InlineData("Remove")]
    [InlineData("AddActive")]
    public async Task Operations_RejectZeroAmount(string operation)
    {
        var subAction = new ManagePointsType
        {
            PointTypeName = "Coins",
            Operation = operation,
            TargetUser = "%UserId%",
            Amount = "0"
        };
        var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["UserId"] = "user-1"
        };

        var subResult = await _handler.ExecuteAsync(subAction, variables);
        Assert.Equal(SubActionOutcome.UserFacingFailure, subResult.Outcome);

        await _pointsSystem.DidNotReceive().AddPointsByUserId(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<long>());
        await _pointsSystem.DidNotReceive().RemovePointsFromUserByUserId(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<long>());
        await _pointsSystem.DidNotReceive().AddPointsToActiveUsers(Arg.Any<Guid>(), Arg.Any<long>());
    }
}