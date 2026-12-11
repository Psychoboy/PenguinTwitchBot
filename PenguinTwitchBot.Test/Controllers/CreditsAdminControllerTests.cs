using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PenguinTwitchBot.Bot.Overlay;
using PenguinTwitchBot.Bot.Overlay.Credits;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models.Credits;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Test.Controllers;

public class CreditsAdminControllerTests
{
    private readonly ICreditsService _credits = Substitute.For<ICreditsService>();
    private readonly CreditsAdminController _controller;

    public CreditsAdminControllerTests()
    {
        _controller = new CreditsAdminController(_credits, Substitute.For<IOverlaySecurityService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = ProblemServices() } },
        };
    }

    private static IServiceProvider ProblemServices() =>
        new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider();

    private static int StatusOf<T>(ActionResult<T> result) => Assert.IsType<ObjectResult>(result.Result).StatusCode ?? 0;

    private static int? FilterStatus(Exception exception)
    {
        var httpContext = new DefaultHttpContext { RequestServices = ProblemServices() };
        var context = new ExceptionContext(
            new ActionContext(httpContext, new RouteData(), new ActionDescriptor()),
            []) { Exception = exception };
        new ServiceExceptionFilterAttribute().OnException(context);
        return context.ExceptionHandled ? (context.Result as ObjectResult)?.StatusCode : null;
    }

    [Fact]
    public async Task Profiles_RequireNamesAndImportReportsBadJsonAs400()
    {
        var request = new SaveCreditProfileRequest(" ", null, false, new CreditsProfileConfig());
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.CreateProfile(request, CancellationToken.None)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.SaveProfile(Guid.NewGuid(), request, CancellationToken.None)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.CloneProfile(Guid.NewGuid(), new CloneCreditItemRequest(""), CancellationToken.None)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.ImportProfile(new ImportCreditJsonRequest(""), CancellationToken.None)));

        _credits.ImportProfileAsync("{bad", Arg.Any<CancellationToken>()).ThrowsAsync(new JsonException("Unexpected token"));
        _credits.ImportProfileAsync("{}", Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("Profile configuration is missing."));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.ImportProfile(new ImportCreditJsonRequest("{bad"), CancellationToken.None)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.ImportProfile(new ImportCreditJsonRequest("{}"), CancellationToken.None)));
    }

    [Fact]
    public async Task ImportTheme_ReturnsCreatedOrBadRequest()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.ImportTheme(new ImportCreditJsonRequest(" "), CancellationToken.None)));

        _credits.ImportThemeAsync("{bad", Arg.Any<CancellationToken>()).ThrowsAsync(new JsonException("Unexpected token"));
        _credits.ImportThemeAsync("{}", Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("Theme configuration is missing."));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.ImportTheme(new ImportCreditJsonRequest("{bad"), CancellationToken.None)));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.ImportTheme(new ImportCreditJsonRequest("{}"), CancellationToken.None)));

        var imported = new CreditTheme { Id = Guid.NewGuid(), Name = "Shared", ThemeJson = "{}" };
        _credits.ImportThemeAsync("{\"name\":\"Shared\"}", Arg.Any<CancellationToken>()).Returns(imported);
        var result = await _controller.ImportTheme(new ImportCreditJsonRequest("{\"name\":\"Shared\"}"), CancellationToken.None);
        Assert.Equal(StatusCodes.Status201Created, StatusOf(result));
    }

    [Fact]
    public async Task Profiles_TrimNamesAndReportUndeletableProfilesAsConflict()
    {
        _credits.CreateProfileAsync("Main", null, Arg.Any<CreditsProfileConfig?>(), true, Arg.Any<CancellationToken>())
            .Returns(new CreditProfile { Id = Guid.NewGuid(), Name = "Main", IsDefault = true });

        var created = Assert.IsType<ObjectResult>((await _controller.CreateProfile(
            new SaveCreditProfileRequest("  Main ", null, true, new CreditsProfileConfig()), CancellationToken.None)).Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Equal("Main", Assert.IsType<CreditProfileDto>(created.Value).Name);

        _credits.DeleteProfileAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(await _controller.DeleteProfile(Guid.NewGuid(), CancellationToken.None)).StatusCode);
    }

    [Fact]
    public async Task EventsAndRetention_ValidateAndClamp()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(await _controller.AddManualEvent(
            new AddManualCreditEventRequest(" ", null, 5, null, null), CancellationToken.None)));

        Assert.IsType<NoContentResult>(await _controller.SetRetention(new CreditsRetentionRequest(99999), CancellationToken.None));
        await _credits.Received(1).SetRetentionDaysAsync(3650, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ServiceExceptionFilter_MapsServiceExceptionsToProblemStatuses()
    {
        Assert.Equal(StatusCodes.Status404NotFound, FilterStatus(new KeyNotFoundException("missing")));
        Assert.Equal(StatusCodes.Status409Conflict, FilterStatus(new InvalidOperationException("duplicate name")));
        Assert.Equal(StatusCodes.Status400BadRequest, FilterStatus(new ArgumentException("bad")));
        Assert.Null(FilterStatus(new ObjectDisposedException("scope")));
        Assert.Null(FilterStatus(new TimeoutException()));
    }

    [Fact]
    public void CreditsAdminController_UsesServiceExceptionFilter()
    {
        Assert.NotNull(typeof(CreditsAdminController).GetCustomAttributes(typeof(ServiceExceptionFilterAttribute), inherit: false).SingleOrDefault());
    }
}
