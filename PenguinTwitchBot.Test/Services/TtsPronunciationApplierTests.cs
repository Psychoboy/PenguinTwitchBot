using PenguinTwitchBot.Services;
using Xunit;

namespace PenguinTwitchBot.Test.Services
{
    public class TtsPronunciationApplierTests
    {
        private static readonly TtsPronunciation[] Bullet = [new("bu11etman", "bulletman")];

        [Theory]
        [InlineData("bu11etman says hi", "bulletman says hi")]
        [InlineData("Thanks BU11ETMAN!", "Thanks bulletman!")]
        [InlineData("hey @bu11etman, welcome", "hey bulletman, welcome")]
        [InlineData("bu11etman2 says hi", "bu11etman2 says hi")]
        [InlineData("xbu11etman says hi", "xbu11etman says hi")]
        [InlineData("bu11etman_ says hi", "bu11etman_ says hi")]
        public void Apply_ReplacesWholeWordsOnly(string input, string expected)
        {
            Assert.Equal(expected, TtsPronunciationApplier.Apply(input, Bullet));
        }

        [Fact]
        public void Apply_PrefersLongestMatchAndDoesNotChainReplacements()
        {
            TtsPronunciation[] entries = [new("gg", "good game"), new("gg ez", "good game easy"), new("good", "great")];

            Assert.Equal("good game easy then good game", TtsPronunciationApplier.Apply("gg ez then gg", entries));
        }

        [Fact]
        public void Apply_ReturnsMessageUnchanged_WhenNoEntries()
        {
            Assert.Equal("bu11etman", TtsPronunciationApplier.Apply("bu11etman", []));
        }
    }
}
