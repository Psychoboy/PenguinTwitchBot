using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Commands.Misc;
using PenguinTwitchBot.Bot.Common.Results;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Models.Actions;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public class ActionPackageServiceTests
{
    private readonly IActionManagementService actions = Substitute.For<IActionManagementService>();
    private readonly IActionCommandService commands = Substitute.For<IActionCommandService>();
    private readonly IActionKeywordService keywords = Substitute.For<IActionKeywordService>();
    private readonly IAutoTimers timers = Substitute.For<IAutoTimers>();
    private readonly ICommandHandler commandHandler = Substitute.For<ICommandHandler>();

    public ActionPackageServiceTests()
    {
        commands.GetAllAsync().Returns([]);
        keywords.GetAllAsync().Returns([]);
        timers.GetTimerGroupsAsync().Returns([]);
        commandHandler.GetDefaultCommandsFromDb().Returns([]);
        actions.GetAllActionsAsync().Returns([]);
        actions.CreateActionAsync(Arg.Any<ActionType>()).Returns(ci => ci.Arg<ActionType>());
        commands.AddAsync(Arg.Any<ActionCommand>()).Returns(ci => ci.Arg<ActionCommand>());
    }

    private ActionPackageService CreateService() => new(actions, commands, keywords, timers, commandHandler);

    private static string Package(params ActionImportExportDto[] items) =>
        JsonSerializer.Serialize(new ActionsImportExportPackage { ExportedAt = DateTime.UtcNow, IncludesTriggers = true, Actions = [.. items] });

    private static ActionImportExportDto ActionWithCommands(string name, params string[] commandNames) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Triggers = commandNames.Select(c => new TriggerImportExportDto
        {
            Name = $"!{c}",
            Type = TriggerTypes.Command,
            CommandDefinition = new ActionCommandImportExportDto { CommandName = c }
        }).ToList()
    };

    private static ImportExecuteRequest ExecuteRequest(string json, params ImportResourceDecisionDto[] decisions) =>
        new(json, ImportTriggers: true, UseFileQueueName: false, OverrideQueueName: "", UseFileGroup: false, OverrideGroup: "", decisions.ToList());

    [Fact]
    public async Task Export_RejectsUnknownScope()
    {
        var result = await CreateService().ExportAsync(new ExportPackageRequest("Everything"));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorKind.Validation, result.Error!.Kind);
    }

    [Fact]
    public async Task Preview_RejectsNullTriggerEntries()
    {
        const string json = """{"Actions":[{"Name":"A","Triggers":[null]}]}""";

        var result = await CreateService().PreviewAsync(json);

        Assert.True(result.IsFailure);
        Assert.Contains("null trigger", result.Error!.Message);
    }

    [Fact]
    public async Task Execute_MissingUseExistingCommand_ConflictsBeforeCreatingAnything()
    {
        var json = Package(ActionWithCommands("A", "alpha", "beta"));

        var result = await CreateService().ExecuteImportAsync(
            ExecuteRequest(json, new ImportResourceDecisionDto("Command", "beta", "UseExisting", null)));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorKind.Conflict, result.Error!.Kind);
        await commands.DidNotReceiveWithAnyArgs().AddAsync(default!);
        await actions.DidNotReceiveWithAnyArgs().CreateActionAsync(default!);
    }

    [Fact]
    public async Task Execute_IgnoresDuplicateAndBlankDecisions()
    {
        var json = Package(ActionWithCommands("A", "alpha"));

        var result = await CreateService().ExecuteImportAsync(ExecuteRequest(json,
            new ImportResourceDecisionDto("Command", "alpha", "CreateNew", "first"),
            new ImportResourceDecisionDto("Command", " alpha ", "CreateNew", "second"),
            new ImportResourceDecisionDto("Command", "", "CreateNew", null)));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.ImportedCount);
        await commands.Received(1).AddAsync(Arg.Is<ActionCommand>(c => c.CommandName == "second"));
    }

    [Fact]
    public async Task Execute_CreatesActionWithResolvedCommandTrigger()
    {
        var json = Package(ActionWithCommands("A", "alpha"));

        var result = await CreateService().ExecuteImportAsync(ExecuteRequest(json));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Errors);
        await actions.Received(1).CreateActionAsync(Arg.Is<ActionType>(a =>
            a.Name == "A" && a.QueueName == "Default" && a.Triggers.Single().Name == "!alpha"));
    }

    [Fact]
    public async Task Controller_MapsConflictTo409AndValidationTo400()
    {
        var service = Substitute.For<IActionPackageService>();
        service.ExecuteImportAsync(Arg.Any<ImportExecuteRequest>())
            .Returns(Result<ImportExecuteResponse>.Fail("gone", ErrorKind.Conflict));
        service.PreviewAsync(Arg.Any<string?>())
            .Returns(Result<ImportPreviewResponse>.Fail("bad"));
        var controller = new ActionPackagesController(service);

        var execute = await controller.ExecuteImport(ExecuteRequest("{}"));
        var preview = await controller.PreviewImport(new ImportPreviewRequest("{}"));
        var nullBody = await controller.ExecuteImport(null);

        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(execute.Result).StatusCode);
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(preview.Result).StatusCode);
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ObjectResult>(nullBody.Result).StatusCode);
    }
}
