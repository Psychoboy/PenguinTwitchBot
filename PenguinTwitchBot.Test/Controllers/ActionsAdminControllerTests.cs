using PenguinTwitchBot.Services;
using PenguinTwitchBot.Models.Api.V1;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Features;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Bot.Services;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;

namespace PenguinTwitchBot.Test.Controllers;

public class ActionsAdminControllerTests
{
    private static ActionsAdminController CreateController(IActionManagementService? actionSvc = null) =>
        new(
            actionSvc ?? Substitute.For<IActionManagementService>(),
            Substitute.For<IAction>(),
            Substitute.For<IQueueManager>(),
            Substitute.For<IActionCommandService>(),
            Substitute.For<ICommandHandler>(),
            Substitute.For<IActionKeywordService>(),
            Substitute.For<IAutoTimers>(),
            Substitute.For<IPointsSystem>(),
            Substitute.For<ICounterService>(),
            null!,
            Substitute.For<IFeatureRuntimeCoordinator>());

    private static SubActionEditorController CreateSubActionEditor() => new(null!, Substitute.For<IUploadLimitSettingsService>());

    [Fact]
    public async Task CreateAction_RejectsBlankName()
    {
        var controller = CreateController();
        var result = await controller.CreateAction(new SaveActionRequest(" ", "", true, false, false, false, "default"));
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task CreateTrigger_RejectsUnknownType()
    {
        var controller = CreateController();
        var result = await controller.CreateTrigger(Guid.NewGuid(), new SaveTriggerRequest("Test", "NotARealTrigger", "", true));
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task DuplicateAction_CopiesActionAndSubActions()
    {
        var actionId = Guid.NewGuid();
        var svc = Substitute.For<IActionManagementService>();
        svc.GetActionByIdAsync(actionId).Returns(new ActionType { Id = actionId, Name = "Greeting", Group = "Chat", QueueName = "default" });
        svc.CreateActionAsync(Arg.Any<ActionType>()).Returns(call => call.Arg<ActionType>());

        var controller = CreateController(svc);
        var result = await controller.DuplicateAction(actionId);

        var created = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var dto = Assert.IsType<ActionDetailDto>(created.Value);
        Assert.Equal("Greeting (Copy)", dto.Name);
    }

    private static Dictionary<string, JsonElement> ToJsonValues(object anonymous)
    {
        var json = JsonSerializer.Serialize(anonymous);
        return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;
    }

    [Fact]
    public void PreviewSubActionText_FillsSampleVariablesAndMath()
    {
        var result = CreateSubActionEditor().PreviewSubActionText(new SubActionPreviewRequest(
            new Dictionary<string, string> { ["Text"] = "Thanks %user%, you have $math(%points% * 2)$ points" },
            new Dictionary<string, string> { ["user"] = "PenguinFan", ["points"] = "21" }));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var preview = Assert.IsType<SubActionPreviewResponse>(ok.Value);
        Assert.Equal("Thanks PenguinFan, you have 42 points", preview.Values["Text"]);
        Assert.Null(preview.Condition);
    }

    [Theory]
    [InlineData("%count%", "GreaterThan", "5", "7", true)]
    [InlineData("%count%", "LessThan", "5", "7", false)]
    [InlineData("%count%", "GreaterThan", "5", "seven", false)]
    [InlineData("%count%", "Contains", "EV", "seven", true)]
    public void PreviewSubActionText_EvaluatesConditionLikeTheBot(string left, string op, string right, string count, bool expected)
    {
        var result = CreateSubActionEditor().PreviewSubActionText(new SubActionPreviewRequest(
            null,
            new Dictionary<string, string> { ["count"] = count },
            new SubActionConditionPreviewRequest(left, op, right)));

        var preview = Assert.IsType<SubActionPreviewResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(count, preview.Condition!.Left);
        Assert.Equal(expected, preview.Condition.Result);
    }

    [Fact]
    public void PreviewSubActionText_RejectsUnknownOperatorsAndOversizedInput()
    {
        var controller = CreateSubActionEditor();
        Assert.IsType<ObjectResult>(controller.PreviewSubActionText(new SubActionPreviewRequest(null, null, new SubActionConditionPreviewRequest("a", "Bogus", "b"))).Result);
        Assert.IsType<ObjectResult>(controller.PreviewSubActionText(new SubActionPreviewRequest(null, null, new SubActionConditionPreviewRequest("a", "99", "b"))).Result);
        Assert.IsType<ObjectResult>(controller.PreviewSubActionText(new SubActionPreviewRequest(
            new Dictionary<string, string> { ["Text"] = new string('x', 4001) }, null)).Result);
    }

    [Fact]
    public async Task GetSubActionSchema_SucceedsForEveryRegisteredSubActionType()
    {
        var controller = CreateSubActionEditor();
        foreach (var type in SubActionRegistry.Metadata.Keys.Where(t => t != SubActionTypes.None))
        {
            var result = await controller.GetSubActionSchema(new SubActionSchemaRequest(type.ToString()));
            var ok = Assert.IsType<OkObjectResult>(result.Result);
            var schema = Assert.IsType<SubActionSchemaResponse>(ok.Value);
            Assert.False(string.IsNullOrWhiteSpace(schema.SubActionType));
        }
    }

    [Fact]
    public async Task GetSubActionSchema_PreservesTextAndClearsValidation_ForChannelPointSetEnabledState()
    {
        var controller = CreateSubActionEditor();
        var result = await controller.GetSubActionSchema(new SubActionSchemaRequest(
            nameof(SubActionTypes.ChannelPointSetEnabledState),
            ToJsonValues(new { Text = "Hydrate", Enable = true, Enabled = true })));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var schema = Assert.IsType<SubActionSchemaResponse>(ok.Value);
        Assert.Null(schema.ValidationError);
        Assert.Equal("Hydrate", schema.Values["Text"]);
    }

    [Fact]
    public async Task GetSubActionSchema_CoercesFloatVolume_ForAlert()
    {
        var controller = CreateSubActionEditor();
        var result = await controller.GetSubActionSchema(new SubActionSchemaRequest(
            nameof(SubActionTypes.Alert),
            ToJsonValues(new { Text = "Welcome!", Duration = 5, Volume = 0.5, Enabled = true })));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var schema = Assert.IsType<SubActionSchemaResponse>(ok.Value);
        Assert.Null(schema.ValidationError);
        Assert.Equal(0.5f, Convert.ToSingle(schema.Values["Volume"]));
    }

    [Fact]
    public async Task GetSubActionSchema_CoercesGuidAndClearsValidation_ForObsSetScene()
    {
        var connId = Guid.NewGuid();
        var controller = CreateSubActionEditor();
        var result = await controller.GetSubActionSchema(new SubActionSchemaRequest(
            nameof(SubActionTypes.ObsSetScene),
            ToJsonValues(new { OBSConnectionId = connId.ToString(), SceneName = "Gameplay", Enabled = true })));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var schema = Assert.IsType<SubActionSchemaResponse>(ok.Value);
        Assert.Null(schema.ValidationError);
        Assert.Equal(connId, schema.Values["OBSConnectionId"]);
        Assert.Equal("Gameplay", schema.Values["SceneName"]);
    }
}
