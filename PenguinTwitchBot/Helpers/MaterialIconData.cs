using System.IO.Compression;
using System.Text.Json;

namespace PenguinTwitchBot.Helpers;

// SVG paths exported from MudBlazor 9.14 (MIT); Material icons by Google (Apache 2.0).
internal static class MaterialIconData
{
    public static readonly string[] MaterialStyles = ["Filled", "Outlined", "Rounded", "Sharp", "TwoTone"];
    public static readonly string[] CustomCategories = ["Brands", "FileFormats", "Uncategorized"];

    private static readonly Lazy<Dictionary<string, Dictionary<string, string>>> Sets = new(Load);

    public static IReadOnlyDictionary<string, string> Material(string style) => Sets.Value[style];

    public static IReadOnlyDictionary<string, string> Custom(string category) => Sets.Value["Custom." + category];

    private static Dictionary<string, Dictionary<string, string>> Load()
    {
        using var stream = typeof(MaterialIconData).Assembly.GetManifestResourceStream("PenguinTwitchBot.Resources.MaterialIcons.json.gz")
            ?? throw new InvalidOperationException("Embedded icon data is missing.");
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(gzip)
            ?? throw new InvalidOperationException("Embedded icon data is empty.");
    }
}
