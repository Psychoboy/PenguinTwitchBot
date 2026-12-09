using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Models.Themes;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class ThemesControllerTests
{
    [Fact]
    public async Task GetThemes_ReturnsOnlyEnabledThemesAndDefaultId()
    {
        var enabled = new CustomThemeModel { Id = "default", Name = "Default", IsDefault = true, IsEnabled = true };
        var disabled = new CustomThemeModel { Id = "hidden", Name = "Hidden", IsEnabled = false };

        var (controller, customThemes, _, _) = CreateController([enabled, disabled]);
        customThemes.GetDefaultTheme().Returns(enabled);

        var result = await controller.GetThemes(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payload = Assert.IsType<ThemesResponseDto>(ok.Value);
        Assert.Equal(1, payload.TotalCount);
        Assert.Equal("default", payload.DefaultThemeId);
        Assert.Single(payload.Items);
        Assert.Equal("default", payload.Items[0].Id);
    }

    [Fact]
    public async Task GetThemeById_ReturnsNotFoundProblemDetailsWhenMissingOrDisabled()
    {
        var disabled = new CustomThemeModel { Id = "hidden", Name = "Hidden", IsEnabled = false };
        var (controller, customThemes, _, _) = CreateController([disabled]);
        customThemes.GetThemeByIdAsync("hidden").Returns(disabled);

        var result = await controller.GetThemeById("hidden", CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
        var problem = Assert.IsType<ProblemDetails>(objectResult.Value);
        Assert.Equal(StatusCodes.Status404NotFound, problem.Status);
    }

    [Fact]
    public async Task UpdateMyThemePreference_ReturnsBadRequestWhenThemeIdBlank()
    {
        var (controller, _, _, _) = CreateController([]);

        var result = await controller.UpdateMyThemePreference(
            new UpdateThemePreferenceRequest("   ", true),
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
    }

    [Fact]
    public async Task UpdateMyThemePreference_SavesToDatabaseAndCookieForAuthenticatedUser()
    {
        var ocean = new CustomThemeModel { Id = "ocean", Name = "Ocean", IsEnabled = true };
        var (controller, _, prefService, resolver) = CreateController([ocean], authenticatedUserId: "user-42");
        prefService.SavePreferenceAsync("user-42", "ocean", false).Returns(true);

        var result = await controller.UpdateMyThemePreference(
            new UpdateThemePreferenceRequest("OCEAN", false),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ThemePreferenceDto>(ok.Value);
        Assert.Equal("ocean", dto.ThemeId);
        Assert.False(dto.IsDarkMode);

        await prefService.Received(1).SavePreferenceAsync("user-42", "ocean", false);
        resolver.Received(1).WritePreferenceCookie(controller.Response, "ocean", false);
    }

    [Fact]
    public async Task UpdateMyThemePreference_Returns500AndDoesNotWriteCookieWhenPersistenceFails()
    {
        var ocean = new CustomThemeModel { Id = "ocean", Name = "Ocean", IsEnabled = true };
        var (controller, _, prefService, resolver) = CreateController([ocean], authenticatedUserId: "user-42");
        prefService.SavePreferenceAsync("user-42", "ocean", false).Returns(false);

        var result = await controller.UpdateMyThemePreference(
            new UpdateThemePreferenceRequest("ocean", false),
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, objectResult.StatusCode);
        Assert.IsType<ProblemDetails>(objectResult.Value);
        resolver.DidNotReceive().WritePreferenceCookie(Arg.Any<HttpResponse>(), Arg.Any<string>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task UpdateMyThemePreference_WritesCookieOnlyForAnonymousUser()
    {
        var ocean = new CustomThemeModel { Id = "ocean", Name = "Ocean", IsEnabled = true };
        var (controller, _, prefService, resolver) = CreateController([ocean], authenticatedUserId: null);

        var result = await controller.UpdateMyThemePreference(
            new UpdateThemePreferenceRequest("ocean", true),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ThemePreferenceDto>(ok.Value);
        Assert.Equal("ocean", dto.ThemeId);
        Assert.True(dto.IsDarkMode);

        await prefService.DidNotReceive().SavePreferenceAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>());
        resolver.Received(1).WritePreferenceCookie(controller.Response, "ocean", true);
    }

    private static (
        ThemesController Controller,
        ICustomThemeService CustomThemes,
        IUserThemePreferenceService PrefService,
        IThemePreferenceResolver Resolver)
        CreateController(List<CustomThemeModel> themes, string? authenticatedUserId = null)
    {
        var customThemes = Substitute.For<ICustomThemeService>();
        customThemes.GetThemesAsync().Returns(themes);

        var prefService = Substitute.For<IUserThemePreferenceService>();
        var resolver = Substitute.For<IThemePreferenceResolver>();
        resolver.GetUserId(Arg.Any<ClaimsPrincipal?>()).Returns(authenticatedUserId);

        var httpContext = new DefaultHttpContext();
        if (!string.IsNullOrWhiteSpace(authenticatedUserId))
        {
            httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("UserId", authenticatedUserId)],
                "Cookies"));
        }

        var controller = new ThemesController(customThemes, prefService, resolver)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        return (controller, customThemes, prefService, resolver);
    }
}
