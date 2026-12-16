using System.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using PenguinTwitchBot.Setup;

internal partial class Program
{
    private const string SetupArgument = "--setup";

    private static bool IsSetupRequested(string[] args) =>
        args.Contains(SetupArgument, StringComparer.OrdinalIgnoreCase) ||
        (Environment.GetEnvironmentVariable("PTB_SETUP")?.Trim().ToLowerInvariant() is "true" or "1");

    // Settings are read relative to the working directory, which is wrong when the bot is started by its full path.
    private static void UseProgramDirectoryWhenNeeded()
    {
        const string settingsFile = "appsettings.json";
        if (!File.Exists(settingsFile) && File.Exists(Path.Combine(AppContext.BaseDirectory, settingsFile)))
        {
            Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        }
    }

    private static void ConfigureForwardedHeaders(ForwardedHeadersOptions options)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
        options.RequireHeaderSymmetry = false;
        options.ForwardLimit = null;
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("192.168.0.0/16"));
    }

    private static async Task<SetupOutcome> RunSetupAsync(string[] args, string secretsFile, SetupLogin login)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(o => o.SingleLine = true);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.Extensions.Hosting", LogLevel.None);
        // The bot also reads Kestrel settings from here; setup has to listen on the same address.
        builder.Configuration.AddJsonFile(secretsFile, optional: true, reloadOnChange: false);
        builder.Configuration["Secrets:SecretsConf"] = secretsFile;

        var access = new SetupAccess(code => Console.WriteLine($"  Too many wrong attempts. New setup code: {code}"));
        builder.Services.AddSetup(secretsFile, access, login);
        builder.Services.Configure<ForwardedHeadersOptions>(ConfigureForwardedHeaders);
        builder.WebHost.ConfigureKestrel(ConfigureKestrelHttps);

        await using var app = builder.Build();
        var finished = new TaskCompletionSource<SetupOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.UseSetup(outcome => finished.TrySetResult(outcome));
        app.Lifetime.ApplicationStopping.Register(() => finished.TrySetResult(SetupOutcome.Stopped));

        try
        {
            await app.StartAsync();
        }
        catch (IOException ex)
        {
            Console.WriteLine($"  Setup could not start: {ex.Message}");
            Console.WriteLine("  The bot is probably already running. Close it, then start setup again.");
            if (Environment.UserInteractive && !Console.IsInputRedirected)
            {
                Console.Write("  Press any key to exit...");
                Console.ReadKey(intercept: true);
            }
            Environment.ExitCode = 1;
            return SetupOutcome.Stopped;
        }

        var url = GetLocalUrl(app.Urls);
        Console.WriteLine();
        Console.WriteLine("  PenguinTwitchBot setup");
        Console.WriteLine($"  Open this page in your browser: {url}");
        Console.WriteLine($"  Opening it from another computer? Use this setup code: {access.Code}");
        Console.WriteLine();
        OpenBrowser(url);

        var result = await finished.Task;
        await app.StopAsync();
        if (result != SetupOutcome.Stopped)
        {
            Console.WriteLine(result == SetupOutcome.Completed ? "  Setup finished. Starting the bot..." : "  Setup cancelled. Nothing was changed. Starting the bot...");
        }
        return result;
    }

    internal static string GetLocalUrl(IEnumerable<string> urls)
    {
        var url = urls.OrderBy(u => u.StartsWith("https", StringComparison.OrdinalIgnoreCase)).FirstOrDefault() ?? "http://localhost:5000";
        var address = BindingAddress.Parse(url);
        return address.Host is "0.0.0.0" or "[::]" or "+" or "*"
            ? $"{address.Scheme}://localhost:{address.Port}"
            : url;
    }

    private static void OpenBrowser(string url)
    {
        if (!Environment.UserInteractive || Console.IsInputRedirected || Console.IsOutputRedirected) return;
        if (OperatingSystem.IsLinux() &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))) return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // The address is already on screen.
        }
    }
}
