using System.Net;
using System.Text.Json.Serialization;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.CustomMiddleware;
using PenguinTwitchBot.TwitchApi.Auth;

namespace PenguinTwitchBot.Setup;

public static class SetupEndpoints
{
    public const string RequestHeader = "X-PTB-Setup";
    private const string AllowedItem = "ptb-setup-allowed";

    public static IServiceCollection AddSetup(this IServiceCollection services, string secretsFile, SetupAccess access, SetupLogin login)
    {
        services.AddTwitchAuth();
        services.AddSingleton<ISettingsFileManager, SettingsFileManager>();
        services.AddSingleton(access);
        services.AddSingleton(login);
        services.AddSingleton(sp => new SetupSession(
            sp.GetRequiredService<ISettingsFileManager>(),
            sp.GetRequiredService<IAuthClient>(),
            secretsFile,
            sp.GetRequiredService<ILogger<SetupSession>>(),
            sp.GetRequiredService<IConfiguration>()["DATABASE_PROVIDER"]));
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        return services;
    }

    public static void UseSetup(this WebApplication app, Action<SetupOutcome> finish)
    {
        app.Use((context, next) =>
        {
            context.Items[AllowedItem] = context.RequestServices.GetRequiredService<SetupAccess>().IsAllowed(context);
            return next(context);
        });
        app.UseForwardedHeaders();
        app.UseStaticFiles();

        var api = app.MapGroup("/api/setup");
        api.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            // Browsers won't let another site send this header, so it blocks cross-site form posts.
            if (!HttpMethods.IsGet(context.HttpContext.Request.Method) && !context.HttpContext.Request.Headers.ContainsKey(RequestHeader))
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            try
            {
                return await next(context);
            }
            catch (SetupException ex)
            {
                return Results.Problem(title: "Setup", detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        api.MapGet("/state", (HttpContext context, SetupSession session) =>
            IsAllowed(context) ? session.GetState(Origin(context)) : new SetupState(Authorized: false, RedirectUriAllowed: IsSecure(context)));

        api.MapPost("/unlock", async (UnlockRequest request, HttpContext context, SetupAccess access) =>
        {
            if (!IsSecure(context)) throw new SetupException("Open setup at a localhost or https:// address first.");
            if (!access.TryUnlock(request.Code))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), context.RequestAborted);
                throw new SetupException("That code is not right. Use the latest code shown in the bot's console or log.");
            }
            context.Response.Cookies.Append(SetupAccess.CookieName, access.SessionToken, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = context.Request.IsHttps
            });
            return Results.NoContent();
        });

        var secured = api.MapGroup("").AddEndpointFilter(async (context, next) =>
            IsAllowed(context.HttpContext) ? await next(context) : Results.StatusCode(StatusCodes.Status401Unauthorized));

        secured.MapPost("/twitch-app", async (TwitchAppRequest request, HttpContext context, SetupSession session) =>
        {
            await session.SetTwitchAppAsync(request);
            return session.GetState(Origin(context));
        });
        secured.MapPost("/authorize", (AuthorizeRequest request, HttpContext context, SetupSession session) =>
            new AuthorizeResponse(session.BeginSignIn(request.Account, request.OtherBrowser, Origin(context))));
        secured.MapPost("/use-streamer-as-bot", (HttpContext context, SetupSession session) =>
        {
            session.UseStreamerAsBot();
            return session.GetState(Origin(context));
        });
        secured.MapPost("/test-database", async (TestDatabaseRequest request) =>
            Results.Ok(new { Message = await SetupSession.TestPostgresAsync(request.ConnectionString) }));
        secured.MapPost("/complete", async (CompleteRequest request, HttpContext context, SetupSession session, SetupLogin login) =>
        {
            if (await session.CompleteAsync(request) is { } streamer)
            {
                context.Response.Cookies.Append(SetupLogin.CookieName, login.Issue(streamer), new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = context.Request.IsHttps,
                    MaxAge = SetupLogin.Lifetime
                });
            }
            FinishAfterResponse(context, finish, SetupOutcome.Completed);
            return Results.NoContent();
        });
        secured.MapPost("/cancel", (HttpContext context, SetupSession session) =>
        {
            session.Cancel();
            FinishAfterResponse(context, finish, SetupOutcome.Cancelled);
            return Results.NoContent();
        });

        // Protected by the one-time state value, because the bot account may sign in from a different browser.
        app.MapGet("/redirect", async (string? state, string? code, string? error, SetupSession session) =>
        {
            var result = await session.FinishSignInAsync(state, code, error);
            if (result is not { OtherBrowser: true } other) return Results.Redirect("/");
            var message = other.Login == null
                ? "Sign-in did not work. Go back to the setup page to see why."
                : $"Signed in as {WebUtility.HtmlEncode(other.Login)}. You can close this window and go back to the setup page.";
            return Results.Content($"<!DOCTYPE html><html lang=\"en\"><title>PenguinTwitchBot setup</title><body style=\"font-family:sans-serif;margin:3rem\"><p>{message}</p></body></html>", "text/html; charset=utf-8");
        });

        app.Map("/api/{**path}", () => Results.NotFound());
        app.MapFallback((IWebHostEnvironment environment, HttpContext context) =>
        {
            var page = environment.WebRootFileProvider.GetFileInfo("app/setup.html");
            context.Response.Headers.CacheControl = "no-store";
            return page is { Exists: true, PhysicalPath: { } path }
                ? Results.File(path, "text/html; charset=utf-8")
                : Results.Text("The setup page is missing. Download the full package again, or run 'npm run build' in PenguinTwitchBot.Web.", statusCode: StatusCodes.Status500InternalServerError);
        });
    }

    private static bool IsAllowed(HttpContext context) => context.Items[AllowedItem] is true && IsSecure(context);

    // Twitch refuses to sign anyone in at other addresses, and the Client Secret would cross the network unencrypted.
    private static bool IsSecure(HttpContext context) => SetupSession.IsRedirectAllowed(Origin(context));

    private static string Origin(HttpContext context) =>
        $"{context.Request.Scheme}://{context.Request.Host.Value}{context.Request.PathBase.Value}".TrimEnd('/');

    private static void FinishAfterResponse(HttpContext context, Action<SetupOutcome> finish, SetupOutcome outcome) =>
        context.Response.OnCompleted(() =>
        {
            finish(outcome);
            return Task.CompletedTask;
        });
}
