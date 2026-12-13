using PenguinTwitchBot.Bot.Actions.SubActions.Handlers;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions;

public class FishingGiveItemToPlayerTargetTests
{
    [Theory]
    [InlineData("%userid%", "12345", true, "12345")]
    [InlineData("%UserId%", "12345", true, "12345")]
    [InlineData("%user_id%", "12345", true, "12345")]
    [InlineData("%targetuserid%", "12345", true, "12345")]
    [InlineData("id:12345", "id:12345", true, "12345")]
    [InlineData("%user%", "id:777", true, "777")]
    [InlineData("12345678", "12345678", false, "12345678")]
    [InlineData("%user%", "penguinfan", false, "penguinfan")]
    [InlineData("%userid% extra", "12345 extra", false, "12345 extra")]
    public void TryGetUserId_OnlyTreatsUserIdTemplatesAndPrefixedValuesAsIds(string template, string resolved, bool expectedIsId, string expectedValue)
    {
        var isId = FishingGiveItemToPlayerHandler.TryGetUserId(template, resolved, out var value);

        Assert.Equal(expectedIsId, isId);
        Assert.Equal(expectedValue, value);
    }
}
