using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Music;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models;
using PenguinTwitchBot.Models.Api.V1;

namespace PenguinTwitchBot.Test.Controllers;

public class MusicControllerTests
{
    [Fact]
    public async Task BanSong_ReturnsBadRequestWhenInputBlank()
    {
        var controller = new MusicController(
            null!,
            Substitute.For<IBannedSongService>(),
            Substitute.For<ISongCooldownService>());

        var result = await controller.BanSong(new BanSongRequest("  ", null, null));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task BanSong_ReturnsBannedDtoWhenValid()
    {
        var bannedSvc = Substitute.For<IBannedSongService>();
        bannedSvc.BanSongAsync("dQw4w9WgXcQ", "Rick", "Meme", "UI").Returns(new BannedSong
        {
            Id = Guid.NewGuid(),
            SongId = "dQw4w9WgXcQ",
            Title = "Rick",
            Reason = "Meme",
            BannedBy = "UI",
            BannedAt = DateTime.UtcNow
        });

        var controller = new MusicController(null!, bannedSvc, Substitute.For<ISongCooldownService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.BanSong(new BanSongRequest("dQw4w9WgXcQ", "Rick", "Meme"));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<BannedSongDto>(ok.Value);
        Assert.Equal("dQw4w9WgXcQ", dto.SongId);
    }

    [Fact]
    public async Task GetCooldowns_ReturnsSettingsAndActiveItems()
    {
        var cooldownSvc = Substitute.For<ISongCooldownService>();
        cooldownSvc.GetSettingsAsync().Returns(new SongCooldownSettings { Enabled = true, CooldownMinutes = 45 });
        cooldownSvc.GetActiveCooldownsAsync().Returns([
            new SongCooldown
            {
                Id = Guid.NewGuid(),
                SongId = "abc12345678",
                Title = "Cool Song",
                CooldownExpiresAt = DateTime.UtcNow.AddMinutes(30),
                AddedBy = "Streamer"
            }
        ]);

        var controller = new MusicController(null!, Substitute.For<IBannedSongService>(), cooldownSvc);

        var result = await controller.GetCooldowns();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<SongCooldownsStateDto>(ok.Value);
        Assert.True(dto.Settings.Enabled);
        Assert.Equal(45, dto.Settings.CooldownMinutes);
        Assert.Single(dto.ActiveCooldowns);
    }

    [Fact]
    public async Task CooldownSong_UsesConfiguredMinutes()
    {
        var cooldownSvc = Substitute.For<ISongCooldownService>();
        cooldownSvc.GetSettingsAsync().Returns(new SongCooldownSettings { Enabled = true, CooldownMinutes = 30 });

        var controller = new MusicController(null!, Substitute.For<IBannedSongService>(), cooldownSvc)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.CooldownSong(new CooldownSongRequest("abc12345678", "Recent Song"));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<MusicActionMessageDto>(ok.Value);
        Assert.Contains("30 min", dto.Message);
        await cooldownSvc.Received(1).AddCooldownAsync("abc12345678", "Recent Song", TimeSpan.FromMinutes(30), "Music UI");
    }

    [Fact]
    public async Task StealSong_ReturnsBadRequestWhenSongIdBlank()
    {
        var controller = new MusicController(
            null!,
            Substitute.For<IBannedSongService>(),
            Substitute.For<ISongCooldownService>());

        var result = await controller.StealSong(new StealSongRequest("  "));

        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }
}
