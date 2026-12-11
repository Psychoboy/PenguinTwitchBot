using Microsoft.AspNetCore.Hosting;
using NSubstitute;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public sealed class SpaBuildVersionProviderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "spa-build-" + Guid.NewGuid().ToString("N"));
    private readonly SpaBuildVersionProvider _provider;

    public SpaBuildVersionProviderTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "app"));
        var env = Substitute.For<IWebHostEnvironment>();
        env.WebRootPath.Returns(_root);
        _provider = new SpaBuildVersionProvider(env);
    }

    private string IndexPath => Path.Combine(_root, "app", "index.html");

    [Fact]
    public void ReturnsEmptyWhenIndexIsMissing()
    {
        Assert.Equal(string.Empty, _provider.GetBuildId());
    }

    [Fact]
    public void ChangesWhenIndexIsRebuilt()
    {
        File.WriteAllText(IndexPath, "<script src=\"/app/assets/index-aaa.js\"></script>");
        File.SetLastWriteTimeUtc(IndexPath, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var first = _provider.GetBuildId();

        Assert.Equal(16, first.Length);
        Assert.Equal(first, _provider.GetBuildId());

        File.WriteAllText(IndexPath, "<script src=\"/app/assets/index-bbb.js\"></script>");
        File.SetLastWriteTimeUtc(IndexPath, new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));

        Assert.NotEqual(first, _provider.GetBuildId());
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }
}
