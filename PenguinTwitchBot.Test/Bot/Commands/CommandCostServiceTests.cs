using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Points;

namespace PenguinTwitchBot.Test.Bot.Commands;

public class CommandCostServiceTests
{
    private static readonly Guid PointTypeId = Guid.NewGuid();
    private readonly IPointsSystem _points = Substitute.For<IPointsSystem>();
    private readonly IServiceBackbone _backbone = Substitute.For<IServiceBackbone>();
    private readonly CommandCostService _service;

    public CommandCostServiceTests()
    {
        _points.GetPointTypeById(PointTypeId).Returns(new PointType { Id = PointTypeId, Name = "Fish" });
        _service = new CommandCostService(_points, _backbone, Substitute.For<ILogger<CommandCostService>>());
    }

    private static BaseCommandProperties Command(int cost = 100) => new() { CommandName = "horn", Cost = cost, PointTypeId = PointTypeId };

    private static CommandEventArgs Viewer() => new() { Command = "horn", UserId = "42", Name = "viewer", DisplayName = "Viewer" };

    [Fact]
    public async Task TryCharge_EnoughPoints_TakesCost()
    {
        _points.RemovePointsFromUserByUserId("42", PointTypeId, 100).Returns(true);

        Assert.True(await _service.TryChargeAsync(Command(), Viewer()));

        await _points.Received(1).RemovePointsFromUserByUserId("42", PointTypeId, 100);
        await _backbone.DidNotReceiveWithAnyArgs().SendChatMessage(default!, default(string)!);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task TryCharge_NotEnough_RefusesAndAnnouncesWhenAsked(bool announce, int messages)
    {
        Assert.False(await _service.TryChargeAsync(Command(), Viewer(), announce));

        await _backbone.Received(messages).SendChatMessage("Viewer", Arg.Is<string>(x => x.Contains("!horn costs 100 Fish")));
    }

    [Fact]
    public async Task NothingToCharge_RunsFreeAndRefundsNothing()
    {
        var noPointType = Command();
        noPointType.PointTypeId = null;
        var deletedPointType = Command();
        deletedPointType.PointTypeId = Guid.NewGuid();
        var skipped = Viewer();
        skipped.SkipCost = true;
        var anonymous = Viewer();
        anonymous.UserId = "";

        foreach (var (command, args) in new[]
        {
            (Command(0), Viewer()), (noPointType, Viewer()), (deletedPointType, Viewer()), (Command(), skipped), (Command(), anonymous)
        })
        {
            Assert.True(await _service.TryChargeAsync(command, args));
            await _service.RefundAsync(command, args);
        }

        await _points.DidNotReceiveWithAnyArgs().RemovePointsFromUserByUserId(default!, default, default);
        await _points.DidNotReceiveWithAnyArgs().AddPointsByUserId(default!, default, default);
    }

    [Fact]
    public async Task Refund_GivesCostBack()
    {
        await _service.RefundAsync(Command(), Viewer());

        await _points.Received(1).AddPointsByUserId("42", PointTypeId, 100);
    }
}
