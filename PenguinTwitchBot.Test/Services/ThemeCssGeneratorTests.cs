using PenguinTwitchBot.Models.Themes;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public class ThemeCssGeneratorTests
{
    private readonly ThemeCssGenerator _generator = new();

    [Fact]
    public void GenerateCssVariables_UsesDarkPaletteWhenDarkModeEnabled()
    {
        var theme = new CustomThemeModel
        {
            Id = "ocean",
            Name = "Ocean",
            LightPalette = new ThemePaletteModel { Primary = "#112233", Background = "#FAFAFA" },
            DarkPalette = new ThemePaletteModel { Primary = "#44AAFF", Background = "#0A1929" }
        };

        var css = _generator.GenerateCssVariables(theme, isDarkMode: true);

        Assert.Contains("color-scheme: dark;", css);
        Assert.Contains("--ptb-primary: #44AAFF;", css);
        Assert.Contains("--ptb-background: #0A1929;", css);
        Assert.DoesNotContain("#112233", css);
    }

    [Fact]
    public void GenerateCssVariables_SkipsUnsafeCssValues()
    {
        var theme = new CustomThemeModel
        {
            Id = "unsafe",
            Name = "Unsafe",
            DarkPalette = new ThemePaletteModel
            {
                Primary = "#44AAFF; } body { display: none; }",
                Secondary = "rgba(10, 20, 30, 0.5)"
            }
        };

        var css = _generator.GenerateCssVariables(theme, isDarkMode: true);

        Assert.DoesNotContain("display: none", css);
        Assert.Contains("--ptb-secondary: rgba(10, 20, 30, 0.5);", css);
    }

    [Fact]
    public void InjectThemeIntoHtml_SetsColorSchemeAttributeAndReplacesPlaceholder()
    {
        var theme = new CustomThemeModel
        {
            Id = "sunset",
            Name = "Sunset </script>",
            LightPalette = new ThemePaletteModel { Primary = "#FF5500" }
        };
        var html = $"<!DOCTYPE html><html lang=\"en\"><head>{ThemeCssGenerator.ThemeCssPlaceholder}</head><body></body></html>";

        var result = _generator.InjectThemeIntoHtml(html, theme, isDarkMode: false);

        Assert.Contains("data-mantine-color-scheme=\"light\"", result);
        Assert.Contains("<style id=\"ptb-theme\">", result);
        Assert.Contains("--ptb-primary: #FF5500;", result);
        Assert.Contains("window.__PTB_INITIAL_THEME__=", result);
        Assert.DoesNotContain("Sunset </script>", result);
        Assert.Contains(@"Sunset \u003C/script\u003E", result);
        Assert.DoesNotContain(ThemeCssGenerator.ThemeCssPlaceholder, result);
    }
}
