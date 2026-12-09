using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Models.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public class LiveGamesControllerTests
{
    [Fact]
    public async Task GetSnapshot_ReturnsSnapshotFromService()
    {
        var service = Substitute.For<IViewerGameActionService>();
        var emotes = Substitute.For<IEmoteService>();
        var expected = new LiveGamesSnapshot(true, true, true, null, [], [], null);
        service.GetLiveGamesSnapshotAsync(null, null, Arg.Any<CancellationToken>()).Returns(expected);

        var controller = new LiveGamesController(service, emotes)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetSnapshot(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(expected, ok.Value);
    }

    [Fact]
    public async Task VoteStarship_ReturnsBadRequestWhenChoiceIdBlank()
    {
        var service = Substitute.For<IViewerGameActionService>();
        var emotes = Substitute.For<IEmoteService>();
        var controller = new LiveGamesController(service, emotes)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.VoteStarship(new VoteStarshipRequest("  "), CancellationToken.None);

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task GetEmotes_FiltersAndOrdersByPriority()
    {
        var service = Substitute.For<IViewerGameActionService>();
        var emotes = new StubEmoteService(
            new Dictionary<string, string>
            {
                ["penguinWave"] = "https://cdn.example/wave.png",
                ["coolPenguin"] = "https://cdn.example/cool.png",
                ["unrelated"] = "https://cdn.example/other.png"
            },
            new Dictionary<string, int>
            {
                ["penguinWave"] = 10,
                ["coolPenguin"] = 5
            });

        var controller = new LiveGamesController(service, emotes)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetEmotes(search: "penguin");

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<LiveGameEmotesResponseDto>(ok.Value);
        Assert.Equal(3, dto.TotalCount);
        Assert.Equal(2, dto.Items.Count);
        Assert.Equal("penguinWave", dto.Items[0].Name);
        Assert.Equal("coolPenguin", dto.Items[1].Name);
    }

    private sealed class StubEmoteService(
        Dictionary<string, string> emotes,
        Dictionary<string, int> priorities) : IEmoteService
    {
        public Task<Dictionary<string, string>> GetEmotesAsync() => Task.FromResult(emotes);
        public Task<Dictionary<string, string>> RefreshEmotesAsync() => Task.FromResult(emotes);
        public Task<string?> ResolveEmoteUrlAsync(string emoteName) =>
            Task.FromResult(emotes.TryGetValue(emoteName, out var url) ? url : null);
        public void TrackEmote(string name, string url) { }
        public Task<Dictionary<string, int>> GetChannelEmotePrioritiesAsync() => Task.FromResult(priorities);
    }
}
