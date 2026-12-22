using System.Text.Json;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Repository.Repositories;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Actions.SubActions
{
    public class SkipRemovedSubActionsConverterTests
    {
        private static readonly JsonSerializerOptions Options = new() { TypeInfoResolver = new SubActionTypeResolver() };

        [Fact]
        public void Deserialize_NestedRemovedSubActionType_IsDropped()
        {
            const string json = """
                {"$type":"LogicIfElse","TrueSubActions":[
                    {"$type":"CurlingSlide","Username":"%User%"},
                    {"$type":"SendMessage","Text":"hi"}
                ],"FalseSubActions":[{"$type":"CurlingStartSession"}]}
                """;

            var result = Assert.IsType<LogicIfElseType>(JsonSerializer.Deserialize<SubActionType>(json, Options));

            Assert.IsType<SendMessageType>(Assert.Single(result.TrueSubActions));
            Assert.Empty(result.FalseSubActions);
        }

        [Fact]
        public void RoundTrip_KeepsNestedTypes()
        {
            var original = new LogicIfElseType
            {
                TrueSubActions = [new SendMessageType { Text = "hi" }],
                FalseSubActions = [new LogicIfElseType { TrueSubActions = [new DelayType()] }]
            };

            var json = JsonSerializer.Serialize<SubActionType>(original, Options);
            var result = Assert.IsType<LogicIfElseType>(JsonSerializer.Deserialize<SubActionType>(json, Options));

            Assert.Equal("hi", Assert.IsType<SendMessageType>(Assert.Single(result.TrueSubActions)).Text);
            var nested = Assert.IsType<LogicIfElseType>(Assert.Single(result.FalseSubActions));
            Assert.IsType<DelayType>(Assert.Single(nested.TrueSubActions));
        }
    }
}
