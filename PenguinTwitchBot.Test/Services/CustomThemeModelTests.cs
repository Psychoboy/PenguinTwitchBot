using PenguinTwitchBot.Models.Themes;
using Xunit;

namespace PenguinTwitchBot.Test.Services;

public class CustomThemeModelTests
{
    [Fact]
    public void Clone_CreatesDeepCopy_WithNewId()
    {
        var original = new CustomThemeModel
        {
            Id = "original-id",
            Name = "Original",
            Description = "Original description",
            IsDefault = true,
            LightPalette = new ThemePaletteModel { Primary = "#111111" },
            DarkPalette = new ThemePaletteModel { Primary = "#222222" }
        };

        var clone = original.Clone("Cloned Theme");

        Assert.NotEqual(original.Id, clone.Id);
        Assert.Equal("Cloned Theme", clone.Name);
        Assert.Equal("Original description", clone.Description);
        Assert.False(clone.IsDefault);
        Assert.True(clone.IsEnabled);
        Assert.Equal("#111111", clone.LightPalette.Primary);
        Assert.Equal("#222222", clone.DarkPalette.Primary);

        // Modifying clone should not modify original
        clone.LightPalette.Primary = "#999999";
        Assert.Equal("#111111", original.LightPalette.Primary);
    }

    [Fact]
    public void DefaultPalettes_UseTheOriginalDefaultColors()
    {
        var light = ThemePaletteModel.DefaultLight();
        var dark = ThemePaletteModel.DefaultDark();

        Assert.Equal(("#594ae2", "#ffffff", "#00000089"), (light.Primary, light.Background, light.TextSecondary));
        Assert.Equal(("#776be7", "#32333d", "#ffffffb2"), (dark.Primary, dark.Background, dark.TextPrimary));

        var colors = new[] { light, dark }
            .SelectMany(palette => typeof(ThemePaletteModel).GetProperties().Select(property => property.GetValue(palette) as string))
            .OfType<string>()
            .ToList();
        Assert.Equal(58, colors.Count);
        Assert.All(colors, color => Assert.Equal(color, ThemePaletteModel.NormalizeColor(color)));
    }

    [Fact]
    public void NormalizeColors_ConvertsLongRgbaToHexA()
    {
        var model = new ThemePaletteModel
        {
            TextPrimary = "rgba(255,255,255,0.69999999)",
            TextSecondary = "rgba(0,0,0,0.87000001)"
        };

        model.NormalizeColors();

        Assert.StartsWith("#ffffff", model.TextPrimary);
        Assert.Equal(9, model.TextPrimary!.Length);
        Assert.StartsWith("#000000", model.TextSecondary);
        Assert.Equal(9, model.TextSecondary!.Length);
    }

    [Fact]
    public void ToRoundedRgbaString_RoundsAlphaCorrectly()
    {
        var color = ThemeColor.Parse("rgba(255, 255, 255, 0.69999999)");
        var rounded = ThemePaletteModel.ToRoundedRgbaString(color, 2);

        Assert.Equal("rgba(255,255,255,0.7)", rounded.Replace(" ", ""));
    }

    [Theory]
    [InlineData("#123", "#112233ff")]
    [InlineData("#1234", "#11223344")]
    [InlineData("ABCDEF", "#abcdefff")]
    [InlineData("  #12345678  ", "#12345678")]
    [InlineData("rgb( 10 , 20 , 30 )", "#0a141eff")]
    [InlineData("RGBA(1,2,3,.5)", "#0102037f")]
    [InlineData("rgba(255,255,255,0.7)", "#ffffffb2")]
    [InlineData("rgba(1,2,3,1.5)", "#010203ff")]
    public void ThemeColor_ParsesSupportedFormats(string input, string expectedHexA)
    {
        Assert.Equal(expectedHexA, ThemeColor.Parse(input).ToHexA());
    }

    [Theory]
    [InlineData("##123456")]
    [InlineData("#12345")]
    [InlineData("#gggggg")]
    [InlineData("red")]
    [InlineData("rgba(300,2,3,0.5)")]
    [InlineData("rgb(1,2,3,0.5)")]
    [InlineData("rgba(1,2,3)")]
    public void ThemeColor_RejectsUnsupportedValues(string input)
    {
        Assert.False(ThemeColor.TryParse(input, out _));
    }

    [Theory]
    [InlineData("#38bdf8", "#38bdf8")]
    [InlineData("#38BDF8", "#38bdf8")]
    [InlineData("#38bdf8b3", "#38bdf8b3")]
    [InlineData("#xyz", "")]
    [InlineData("not-a-color", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void NormalizeColor_ValidatesValuesAndReturnsEmptyOnFailure(string? input, string expected)
    {
        var result = ThemePaletteModel.NormalizeColor(input);
        Assert.Equal(expected, result);
    }
}
