using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PenguinTwitchBot.Services;

public sealed class ThemeMetricsService(
    IUserThemePreferenceService preferenceService,
    ICustomThemeService customThemeService,
    ILogger<ThemeMetricsService> logger) : IHostedService
{
    internal static readonly Prometheus.Gauge UserThemePreferences = Prometheus.Metrics.CreateGauge(
        "user_theme_preferences",
        "Number of users with configured theme preferences",
        ["theme_id", "theme_name", "mode"]);

    private readonly HashSet<(string ThemeId, string ThemeName, string Mode)> _publishedLabels = [];
    private readonly Lock _metricsLock = new();

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            Prometheus.Metrics.DefaultRegistry.AddBeforeCollectCallback(UpdateMetricsAsync);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to register Prometheus before-collect callback for theme metrics");
        }

        customThemeService.ThemesChanged += HandleThemesChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        customThemeService.ThemesChanged -= HandleThemesChanged;
        return Task.CompletedTask;
    }

    private async void HandleThemesChanged(object? sender, EventArgs e)
    {
        try
        {
            await UpdateMetricsAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating theme metrics after themes changed");
        }
    }

    public async Task UpdateMetricsAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested) return;
        try
        {
            var themes = customThemeService.GetCachedThemes();
            var prefCounts = (await preferenceService.GetThemePreferenceCountsAsync())
                .ToDictionary(c => (c.ThemeId, c.IsDarkMode), c => c.Count);

            lock (_metricsLock)
            {
                var currentLabels = new HashSet<(string ThemeId, string ThemeName, string Mode)>();

                foreach (var theme in themes)
                {
                    foreach (var isDark in new[] { true, false })
                    {
                        var modeStr = isDark ? "dark" : "light";
                        currentLabels.Add((theme.Id, theme.Name, modeStr));
                        prefCounts.TryGetValue((theme.Id, isDark), out var prefCount);
                        UserThemePreferences.WithLabels(theme.Id, theme.Name, modeStr).Set(prefCount);
                    }
                }

                foreach (var stale in _publishedLabels.Where(l => !currentLabels.Contains(l)))
                {
                    UserThemePreferences.RemoveLabelled(stale.ThemeId, stale.ThemeName, stale.Mode);
                }

                _publishedLabels.Clear();
                _publishedLabels.UnionWith(currentLabels);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating theme metrics");
        }
    }
}
