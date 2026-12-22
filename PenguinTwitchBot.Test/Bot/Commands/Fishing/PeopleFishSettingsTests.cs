using PenguinTwitchBot.Bot.Commands.Fishing.PeopleFish;
using PenguinTwitchBot.Database.Bot.Models.Fishing;

namespace PenguinTwitchBot.Test.Bot.Commands.Fishing;

public class PeopleFishSettingsTests
{
    [Fact]
    public void Defaults_FollowTheRoleRarities()
    {
        var settings = new PeopleFishSettings();

        Assert.False(settings.Enabled);
        Assert.Equal(FishRarity.Mythical, settings.RoleSettings(PeopleFishRoles.Moderator).Rarity);
        Assert.Equal(FishRarity.Legendary, settings.RoleSettings(PeopleFishRoles.Vip).Rarity);
        Assert.Equal(FishRarity.Epic, settings.RoleSettings(PeopleFishRoles.Subscriber).Rarity);
        Assert.Equal("Mods & VIPs", settings.RoleSettings(PeopleFishRoles.Vip).Category);
        Assert.Equal("Subscribers", settings.RoleSettings(PeopleFishRoles.Subscriber).Category);
        Assert.All(settings.Roles.Values, role => Assert.Equal(25, role.SharePercent));
        PeopleFishStore.Validate(settings);
    }

    [Fact]
    public void Normalize_CompletesRolesAndPriorityAndCleansOptOuts()
    {
        var settings = new PeopleFishSettings
        {
            Roles = new() { ["VIP"] = new() { SharePercent = 10 } },
            RolePriority = ["subscriber", "bogus", "SUBSCRIBER"],
            OptedOut = [" 42 ", "", "42", null!],
        };

        PeopleFishStore.Normalize(settings);

        Assert.Equal(10, settings.Roles[PeopleFishRoles.Vip].SharePercent);
        Assert.Equal(PeopleFishRoles.All.Count, settings.Roles.Count);
        Assert.Equal([PeopleFishRoles.Subscriber, PeopleFishRoles.Moderator, PeopleFishRoles.Vip], settings.RolePriority);
        Assert.Equal(["42"], settings.OptedOut);
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(101, "")]
    [InlineData(25, "category")]
    public void Validate_RejectsBadRoleSettings(int share, string problem)
    {
        var settings = new PeopleFishSettings();
        var role = settings.Roles[PeopleFishRoles.Vip];
        role.SharePercent = share;
        if (problem == "category") role.Category = "   ";

        Assert.Throws<ArgumentException>(() => PeopleFishStore.Validate(settings));
    }

    [Fact]
    public void Validate_RejectsAnUnknownRarity()
    {
        var settings = new PeopleFishSettings();
        settings.Roles[PeopleFishRoles.Moderator].Rarity = (FishRarity)42;

        Assert.Throws<ArgumentException>(() => PeopleFishStore.Validate(settings));
    }
}
