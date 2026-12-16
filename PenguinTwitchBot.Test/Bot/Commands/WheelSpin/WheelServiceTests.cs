using PenguinTwitchBot.Bot.Commands.WheelSpin;
using PenguinTwitchBot.Database.Bot.Models.Wheel;
using Xunit;

namespace PenguinTwitchBot.Test.Bot.Commands.WheelSpin
{
    public class WheelServiceTests
    {
        [Fact]
        public void SelectWinningIndex_SelectsExactCumulativeBoundaries()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "A", Weight = 1.0f },
                new() { Label = "B", Weight = 0.75f },
                new() { Label = "C", Weight = 0.35f },
                new() { Label = "D", Weight = 1.9f }
            ];
            // Total weight = 4.0m
            // A: [0, 1.0), B: [1.0, 1.75), C: [1.75, 2.10), D: [2.10, 4.0)

            Assert.Equal(0, WheelService.SelectWinningIndex(properties, 0m));
            Assert.Equal(0, WheelService.SelectWinningIndex(properties, 0.999999m / 4m));
            Assert.Equal(1, WheelService.SelectWinningIndex(properties, 1.0m / 4m));
            Assert.Equal(1, WheelService.SelectWinningIndex(properties, 1.749999m / 4m));
            Assert.Equal(2, WheelService.SelectWinningIndex(properties, 1.75m / 4m));
            Assert.Equal(2, WheelService.SelectWinningIndex(properties, 2.099999m / 4m));
            Assert.Equal(3, WheelService.SelectWinningIndex(properties, 2.10m / 4m));
            Assert.Equal(3, WheelService.SelectWinningIndex(properties, 0.999999999m));
        }

        [Fact]
        public void SelectWinningIndex_SupportsFineGrainedWeightsAccurately()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "Rare", Weight = 0.005f },
                new() { Label = "Common", Weight = 0.995f }
            ];

            Assert.Equal(0, WheelService.SelectWinningIndex(properties, 0.004999m));
            Assert.Equal(1, WheelService.SelectWinningIndex(properties, 0.005m));
        }

        [Fact]
        public void SelectWinningIndex_SkipsZeroNegativeAndNonFiniteWeights()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "Zero", Weight = 0f },
                new() { Label = "Negative", Weight = -5f },
                new() { Label = "NaN", Weight = float.NaN },
                new() { Label = "Inf", Weight = float.PositiveInfinity },
                new() { Label = "Valid", Weight = 2.5f }
            ];

            Assert.Equal(4, WheelService.SelectWinningIndex(properties, 0m));
            Assert.Equal(4, WheelService.SelectWinningIndex(properties, 0.5m));
            Assert.Equal(4, WheelService.SelectWinningIndex(properties, 0.999999m));
        }

        [Fact]
        public void SelectWinningIndex_ReturnsNegativeOneWhenNoEligibleEntries()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "Zero", Weight = 0f },
                new() { Label = "Negative", Weight = -1f }
            ];

            Assert.Equal(-1, WheelService.SelectWinningIndex(properties, 0.5m));
            Assert.Equal(-1, WheelService.SelectWinningIndex([], 0.5m));
        }

        [Theory]
        [InlineData(-0.01)]
        [InlineData(1.0)]
        [InlineData(1.5)]
        public void SelectWinningIndex_ThrowsWhenSampleOutOfRange(decimal sample)
        {
            List<WheelProperty> properties = [new() { Label = "A", Weight = 1f }];

            Assert.Throws<ArgumentOutOfRangeException>(() => WheelService.SelectWinningIndex(properties, sample));
        }

        [Fact]
        public void SelectWinningIndex_UniformSamplesMatchConfiguredWeights()
        {
            List<WheelProperty> properties =
            [
                new() { Label = "A", Weight = 1.0f },
                new() { Label = "B", Weight = 0.35f },
                new() { Label = "C", Weight = 0.9f },
                new() { Label = "D", Weight = 0.75f }
            ];

            var counts = new int[properties.Count];
            const int samples = 3000;
            for (var i = 0; i < samples; i++)
            {
                var sample = (i + 0.5m) / samples;
                counts[WheelService.SelectWinningIndex(properties, sample)]++;
            }

            Assert.Equal(1000, counts[0]);
            Assert.Equal(350, counts[1]);
            Assert.Equal(900, counts[2]);
            Assert.Equal(750, counts[3]);
        }

        [Theory]
        [InlineData("You won {label}!", "You won Hat!")]
        [InlineData("You won {WheelSpinResult}!", "You won Hat!")]
        [InlineData(null, "")]
        public void FormatWinningMessage_FillsInTheWinningSlice(string? template, string expected)
        {
            Assert.Equal(expected, WheelService.FormatWinningMessage(template, "Hat"));
        }
    }
}
