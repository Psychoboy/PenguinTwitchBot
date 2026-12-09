using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Models.Themes;

namespace PenguinTwitchBot.Services;

public interface IThemeCssGenerator
{
    string GenerateCssVariables(CustomThemeModel theme, bool isDarkMode);
    string InjectThemeIntoHtml(string html, CustomThemeModel theme, bool isDarkMode);
}

public sealed partial class ThemeCssGenerator : IThemeCssGenerator
{
    public const string ThemeCssPlaceholder = "<!-- PTB_THEME_CSS -->";
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    [GeneratedRegex(@"^(#[0-9a-fA-F]{3,8}|(rgb|rgba|hsl|hsla)\([0-9.,%\s/]+\)|[a-zA-Z]{3,20})$", RegexOptions.Compiled)]
    private static partial Regex SafeCssColorRegex();

    public string GenerateCssVariables(CustomThemeModel theme, bool isDarkMode)
    {
        var palette = ThemePaletteDto.FromModel(isDarkMode ? theme.DarkPalette : theme.LightPalette, isDarkMode);
        var sb = new StringBuilder(1024);
        sb.AppendLine(":root {");
        sb.Append("  color-scheme: ").Append(isDarkMode ? "dark" : "light").AppendLine(";");

        AppendVar(sb, "--ptb-primary", palette.Primary);
        AppendVar(sb, "--ptb-secondary", palette.Secondary);
        AppendVar(sb, "--ptb-tertiary", palette.Tertiary);
        AppendVar(sb, "--ptb-info", palette.Info);
        AppendVar(sb, "--ptb-success", palette.Success);
        AppendVar(sb, "--ptb-warning", palette.Warning);
        AppendVar(sb, "--ptb-error", palette.Error);
        AppendVar(sb, "--ptb-dark", palette.Dark);

        AppendVar(sb, "--ptb-primary-contrast", palette.PrimaryContrastText);
        AppendVar(sb, "--ptb-secondary-contrast", palette.SecondaryContrastText);
        AppendVar(sb, "--ptb-tertiary-contrast", palette.TertiaryContrastText);
        AppendVar(sb, "--ptb-info-contrast", palette.InfoContrastText);
        AppendVar(sb, "--ptb-success-contrast", palette.SuccessContrastText);
        AppendVar(sb, "--ptb-warning-contrast", palette.WarningContrastText);
        AppendVar(sb, "--ptb-error-contrast", palette.ErrorContrastText);
        AppendVar(sb, "--ptb-dark-contrast", palette.DarkContrastText);

        AppendVar(sb, "--ptb-background", palette.Background);
        AppendVar(sb, "--ptb-background-gray", palette.BackgroundGray);
        AppendVar(sb, "--ptb-surface", palette.Surface);

        AppendVar(sb, "--ptb-appbar-bg", palette.AppbarBackground);
        AppendVar(sb, "--ptb-appbar-text", palette.AppbarText);

        AppendVar(sb, "--ptb-drawer-bg", palette.DrawerBackground);
        AppendVar(sb, "--ptb-drawer-text", palette.DrawerText);
        AppendVar(sb, "--ptb-drawer-icon", palette.DrawerIcon);

        AppendVar(sb, "--ptb-text-primary", palette.TextPrimary);
        AppendVar(sb, "--ptb-text-secondary", palette.TextSecondary);
        AppendVar(sb, "--ptb-text-disabled", palette.TextDisabled);

        AppendVar(sb, "--ptb-action-default", palette.ActionDefault);
        AppendVar(sb, "--ptb-action-disabled", palette.ActionDisabled);
        AppendVar(sb, "--ptb-action-disabled-bg", palette.ActionDisabledBackground);

        AppendVar(sb, "--ptb-lines-default", palette.LinesDefault);
        AppendVar(sb, "--ptb-lines-inputs", palette.LinesInputs);
        AppendVar(sb, "--ptb-table-lines", palette.TableLines);
        AppendVar(sb, "--ptb-table-striped", palette.TableStriped);
        AppendVar(sb, "--ptb-table-hover", palette.TableHover);
        AppendVar(sb, "--ptb-divider", palette.Divider);
        AppendVar(sb, "--ptb-divider-light", palette.DividerLight);

        sb.Append('}');
        return sb.ToString();
    }

    public string InjectThemeIntoHtml(string html, CustomThemeModel theme, bool isDarkMode)
    {
        var colorScheme = isDarkMode ? "dark" : "light";
        var result = SetHtmlColorSchemeAttribute(html, colorScheme);

        var css = GenerateCssVariables(theme, isDarkMode);
        var initialPayload = JsonSerializer.Serialize(
            new InitialThemePayload(
                ThemeId: theme.Id,
                IsDarkMode: isDarkMode,
                Theme: ThemeSummaryDto.FromModel(theme)),
            WebJsonOptions);
        var safeJson = initialPayload.Replace("</", "<\\/", StringComparison.Ordinal);

        var injection = $"<style id=\"ptb-theme\">\n{css}\n</style>\n<script>window.__PTB_INITIAL_THEME__={safeJson};</script>";

        if (result.Contains(ThemeCssPlaceholder, StringComparison.Ordinal))
        {
            return result.Replace(ThemeCssPlaceholder, injection, StringComparison.Ordinal);
        }

        var headCloseIndex = result.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (headCloseIndex >= 0)
        {
            return result.Insert(headCloseIndex, injection + "\n");
        }

        return injection + "\n" + result;
    }

    private static string SetHtmlColorSchemeAttribute(string html, string colorScheme)
    {
        var htmlTagStart = html.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
        if (htmlTagStart < 0)
        {
            return html;
        }

        var htmlTagEnd = html.IndexOf('>', htmlTagStart);
        if (htmlTagEnd < 0)
        {
            return html;
        }

        var openingTag = html[htmlTagStart..(htmlTagEnd + 1)];
        string updatedTag;
        if (openingTag.Contains("data-mantine-color-scheme=", StringComparison.OrdinalIgnoreCase))
        {
            updatedTag = Regex.Replace(
                openingTag,
                @"data-mantine-color-scheme=""[^""]*""",
                $"data-mantine-color-scheme=\"{colorScheme}\"",
                RegexOptions.IgnoreCase);
        }
        else
        {
            updatedTag = openingTag[..^1] + $" data-mantine-color-scheme=\"{colorScheme}\">";
        }

        return html[..htmlTagStart] + updatedTag + html[(htmlTagEnd + 1)..];
    }

    private static void AppendVar(StringBuilder sb, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var trimmed = value.Trim();
        if (!SafeCssColorRegex().IsMatch(trimmed))
        {
            return;
        }

        sb.Append("  ").Append(name).Append(": ").Append(trimmed).AppendLine(";");
    }

    private sealed record InitialThemePayload(
        string ThemeId,
        bool IsDarkMode,
        ThemeSummaryDto Theme);
}
