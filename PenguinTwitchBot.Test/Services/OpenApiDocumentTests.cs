using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Services;

public class OpenApiDocumentTests
{
    private const string UpdateVariable = "UPDATE_OPENAPI";

    [Fact]
    public async Task CommittedDocument_MatchesControllers()
    {
        var generated = await GenerateAsync();
        var path = Path.Combine(FindRepositoryRoot(), "PenguinTwitchBot.Web", "openapi", "v1.json");

        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, generated);
            return;
        }

        Assert.True(File.Exists(path), $"Missing {path}. Run the backend tests with {UpdateVariable}=1 to create it.");
        var committed = await File.ReadAllTextAsync(path);
        Assert.True(
            string.Equals(Normalize(committed), Normalize(generated), StringComparison.Ordinal),
            $"PenguinTwitchBot.Web/openapi/v1.json is stale. Run `npm run generate:api` in PenguinTwitchBot.Web to update it and the generated TypeScript types.");
    }

    [Fact]
    public async Task Document_MarksPropertiesWithoutDefaultsAsRequired()
    {
        var root = JsonNode.Parse(await GenerateAsync())!;
        var schemas = root["components"]!["schemas"]!;

        var sendMessage = RequiredOf(schemas["HomepageSendMessageRequest"]!);
        Assert.Equal(["message", "sendAs", "sourceOnly"], sendMessage.Order());

        var cloneStart = RequiredOf(schemas["CloneStartTournamentRequest"]!);
        Assert.DoesNotContain("durationOverrideMinutes", cloneStart);
    }

    [Fact]
    public async Task Document_TypesNumbersAsNumbersOnly()
    {
        var root = JsonNode.Parse(await GenerateAsync())!;
        var value = root["components"]!["schemas"]!["HomepageCounterValueDto"]!["properties"]!["value"]!;

        Assert.Equal("integer", value["type"]!.GetValue<string>());
        Assert.Null(value["pattern"]);
    }

    [Fact]
    public async Task Document_OnlyIncludesVersionedApiPaths()
    {
        var root = JsonNode.Parse(await GenerateAsync())!;
        var paths = root["paths"]!.AsObject().Select(p => p.Key).ToList();

        Assert.NotEmpty(paths);
        Assert.All(paths, p => Assert.StartsWith("/api/v1/", p, StringComparison.Ordinal));
    }

    private static async Task<string> GenerateAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(HomepageController).Assembly.GetName().Name,
            EnvironmentName = "Production",
        });
        builder.Services.AddControllers();
        builder.Services.AddPtbOpenApi();
        await using var app = builder.Build();
        app.MapControllers();

        var provider = app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>(OpenApiSetup.DocumentName);
        var document = await provider.GetOpenApiDocumentAsync();
        await using var writer = new StringWriter();
        document.SerializeAsV31(new OpenApiJsonWriter(writer));
        var json = JsonNode.Parse(writer.ToString())!.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        return json.Replace("\r\n", "\n") + "\n";
    }

    private static List<string> RequiredOf(JsonNode schema) =>
        schema["required"]?.AsArray().Select(n => n!.GetValue<string>()).ToList() ?? [];

    private static string Normalize(string json) => json.Replace("\r\n", "\n").TrimEnd();

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PenguinTwitchBot.Web", "package.json")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}
