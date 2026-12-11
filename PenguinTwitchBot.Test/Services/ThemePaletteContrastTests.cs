using PenguinTwitchBot.Models.Themes;
using Xunit;

namespace PenguinTwitchBot.Test.Services;

public class ThemePaletteContrastTests
{
    [Fact]
    public void GetContrastTextColor_ChoosesReadableTextForBrightAndDarkSwatches()
    {
        Assert.Equal("#000000", ThemePaletteModel.GetContrastTextColor("#00D8F6"));
        Assert.Equal("#ffffff", ThemePaletteModel.GetContrastTextColor("#101820"));
    }

    [Fact]
    public void GetContrastTextColor_UsesAnExplicitContrastOverride()
    {
        Assert.Equal("#ffffff", ThemePaletteModel.GetContrastTextColor("#00D8F6", "#FFFFFF"));
        Assert.Equal("#000000", ThemePaletteModel.GetContrastTextColor("#00D8F6", "not-a-color"));
        Assert.True(ThemePaletteModel.GetContrastRatio("#000000", "#00D8F6") >= 4.5);
        Assert.True(ThemePaletteModel.GetContrastRatio("#FFFFFF", "#00D8F6") < 4.5);
    }
}
