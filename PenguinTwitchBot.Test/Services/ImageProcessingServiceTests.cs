using Microsoft.Extensions.Logging.Abstractions;
using PenguinTwitchBot.Services;
using SkiaSharp;
using Xunit;

namespace PenguinTwitchBot.Test.Services;

public sealed class ImageProcessingServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"ptb-images-{Guid.NewGuid():N}");
    private readonly ImageProcessingService _service = new(NullLogger<ImageProcessingService>.Instance);

    public ImageProcessingServiceTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public async Task BatchProcess_UsesNewestFileWhenFormatsShareAName()
    {
        var oldJpg = WriteImage("sunfish.jpg", 10, 10, SKEncodedImageFormat.Jpeg);
        File.SetLastWriteTimeUtc(oldJpg, DateTime.UtcNow.AddDays(-30));
        await using (var upload = new MemoryStream(Encode(40, 20, SKEncodedImageFormat.Png)))
        {
            await _service.ProcessImageAsync(upload, _dir, "sunfish");
        }

        var result = await _service.BatchProcessImagesAsync(_dir, _dir);

        Assert.Equal("sunfish.webp", Path.GetFileName(Assert.Single(result.ProcessedImages).SourceFile));
        using var processed = SKBitmap.Decode(Path.Combine(_dir, "sunfish.webp"));
        Assert.Equal(40, processed.Width);
    }

    [Fact]
    public void DeleteOtherFormats_KeepsWebpAndRemovesOtherFormats()
    {
        WriteImage("sunfish.jpg", 10, 10, SKEncodedImageFormat.Jpeg);
        WriteImage("sunfish_small.png", 10, 10, SKEncodedImageFormat.Png);
        WriteImage("sunfish.webp", 10, 10, SKEncodedImageFormat.Webp);
        WriteImage("sunfish_small.webp", 10, 10, SKEncodedImageFormat.Webp);
        WriteImage("other.jpg", 10, 10, SKEncodedImageFormat.Jpeg);

        _service.DeleteOtherFormats(_dir, "sunfish");

        Assert.Equal(
            ["other.jpg", "sunfish.webp", "sunfish_small.webp"],
            Directory.GetFiles(_dir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    private string WriteImage(string name, int width, int height, SKEncodedImageFormat format)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, Encode(width, height, format));
        return path;
    }

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Teal);
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }
}
