using Microsoft.Extensions.Logging;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.TTS;
using PiperSharp.Models;
using Xunit;

namespace PenguinTwitchBot.Test.Services
{
    public class PiperServiceTests
    {
        private static string GetTestModelsDirectory()
        {
            var repoDir = Path.Combine(Directory.GetCurrentDirectory(), "PenguinTwitchBot", "Data", "piper", "models");
            var directDir = Path.Combine(Directory.GetCurrentDirectory(), "Data", "piper", "models");
            return Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "PenguinTwitchBot", "Data", "piper"))
                ? repoDir
                : directDir;
        }

        [Fact]
        public void IsModelDownloaded_ReturnsFalse_WhenModelDoesNotExist()
        {
            var logger = Substitute.For<ILogger<PiperService>>();
            var service = new PiperService(logger);

            var result = service.IsModelDownloaded("non-existent-voice-xyz");
            Assert.False(result);
        }

        [Fact]
        public void IsModelDownloaded_ReturnsFalse_WhenOnlyOnnxFileExists()
        {
            var logger = Substitute.For<ILogger<PiperService>>();
            var service = new PiperService(logger);

            var testKey = "test_voice-onnx-only";
            var modelsDir = GetTestModelsDirectory();
            var targetDir = Path.Combine(modelsDir, testKey);

            Directory.CreateDirectory(targetDir);
            var onnxFile = Path.Combine(targetDir, $"{testKey}.onnx");
            File.WriteAllText(onnxFile, "dummy");

            try
            {
                // Incomplete bundle (missing .onnx.json and model.json) should return false
                var result = service.IsModelDownloaded(testKey);
                Assert.False(result);
            }
            finally
            {
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, true);
                }
            }
        }

        [Fact]
        public void IsModelDownloaded_ReturnsTrue_WhenCompleteNestedBundleExists()
        {
            var logger = Substitute.For<ILogger<PiperService>>();
            var service = new PiperService(logger);

            var testKey = "test_voice-complete-nested";
            var modelsDir = GetTestModelsDirectory();
            var targetDir = Path.Combine(modelsDir, testKey);

            Directory.CreateDirectory(targetDir);
            File.WriteAllText(Path.Combine(targetDir, $"{testKey}.onnx"), "dummy");
            File.WriteAllText(Path.Combine(targetDir, $"{testKey}.onnx.json"), "{}");
            File.WriteAllText(Path.Combine(targetDir, "model.json"), "{}");

            try
            {
                var result = service.IsModelDownloaded(testKey);
                Assert.True(result);
            }
            finally
            {
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, true);
                }
            }
        }

        [Fact]
        public void IsModelDownloaded_ReturnsTrue_WhenCompleteDirectBundleExists()
        {
            var logger = Substitute.For<ILogger<PiperService>>();
            var service = new PiperService(logger);

            var testKey = "test_voice-complete-direct";
            var modelsDir = GetTestModelsDirectory();
            Directory.CreateDirectory(modelsDir);

            var onnxPath = Path.Combine(modelsDir, $"{testKey}.onnx");
            var onnxJsonPath = Path.Combine(modelsDir, $"{testKey}.onnx.json");
            var modelJsonPath = Path.Combine(modelsDir, "model.json");

            File.WriteAllText(onnxPath, "dummy");
            File.WriteAllText(onnxJsonPath, "{}");
            var createdModelJson = false;
            if (!File.Exists(modelJsonPath))
            {
                File.WriteAllText(modelJsonPath, "{}");
                createdModelJson = true;
            }

            try
            {
                var result = service.IsModelDownloaded(testKey);
                Assert.True(result);
            }
            finally
            {
                if (File.Exists(onnxPath)) File.Delete(onnxPath);
                if (File.Exists(onnxJsonPath)) File.Delete(onnxJsonPath);
                if (createdModelJson && File.Exists(modelJsonPath)) File.Delete(modelJsonPath);
            }
        }

        [Fact]
        public void HasMultiCodepointPhonemes_ReturnsTrue_WhenJsonContainsMultiCodepointPhonemes()
        {
            var tempFile = Path.GetTempFileName();
            try
            {
                var json = """
                {
                    "phoneme_id_map": {
                        "a": [1],
                        "aɪ": [2]
                    }
                }
                """;
                File.WriteAllText(tempFile, json);

                var result = PiperService.HasMultiCodepointPhonemes(tempFile);
                Assert.True(result);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public void HasMultiCodepointPhonemes_ReturnsFalse_WhenJsonContainsOnlySingleCodepointPhonemes()
        {
            var tempFile = Path.GetTempFileName();
            try
            {
                var json = """
                {
                    "phoneme_id_map": {
                        "a": [1],
                        "b": [2],
                        "^": [3],
                        "$": [4]
                    }
                }
                """;
                File.WriteAllText(tempFile, json);

                var result = PiperService.HasMultiCodepointPhonemes(tempFile);
                Assert.False(result);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public void HasMultiCodepointPhonemes_ReturnsFalse_WhenFileDoesNotExist()
        {
            var result = PiperService.HasMultiCodepointPhonemes("non_existent_file.json");
            Assert.False(result);
        }

        [Fact]
        public void HasMultiCodepointPhonemes_ReturnsFalse_WhenNoPhonemeIdMap()
        {
            var tempFile = Path.GetTempFileName();
            try
            {
                File.WriteAllText(tempFile, """{"audio": {"sample_rate": 22050}}""");

                var result = PiperService.HasMultiCodepointPhonemes(tempFile);
                Assert.False(result);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public void IsModelCompatible_ReturnsFalse_WhenModelHasMultiCodepointPhonemes()
        {
            var logger = Substitute.For<ILogger<PiperService>>();
            var service = new PiperService(logger);

            var testKey = "test_voice-incompatible";
            var modelsDir = GetTestModelsDirectory();
            var targetDir = Path.Combine(modelsDir, testKey);

            Directory.CreateDirectory(targetDir);
            var onnxJsonPath = Path.Combine(targetDir, $"{testKey}.onnx.json");
            File.WriteAllText(onnxJsonPath, """
            {
                "phoneme_id_map": {
                    "aɪ": [161]
                }
            }
            """);

            try
            {
                var result = service.IsModelCompatible(testKey);
                Assert.False(result);
            }
            finally
            {
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, true);
                }
            }
        }

        [Fact]
        public void IsModelCompatible_ReturnsTrue_WhenModelHasSingleCodepointPhonemes()
        {
            var logger = Substitute.For<ILogger<PiperService>>();
            var service = new PiperService(logger);

            var testKey = "test_voice-compatible";
            var modelsDir = GetTestModelsDirectory();
            var targetDir = Path.Combine(modelsDir, testKey);

            Directory.CreateDirectory(targetDir);
            var onnxJsonPath = Path.Combine(targetDir, $"{testKey}.onnx.json");
            File.WriteAllText(onnxJsonPath, """
            {
                "phoneme_id_map": {
                    "a": [1],
                    "b": [2]
                }
            }
            """);

            try
            {
                var result = service.IsModelCompatible(testKey);
                Assert.True(result);
            }
            finally
            {
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, true);
                }
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task SynthesizeAsync_ThrowsArgumentException_WhenMessageIsNullOrWhiteSpace(string message)
        {
            var logger = Substitute.For<ILogger<PiperService>>();
            var service = new PiperService(logger);

            await Assert.ThrowsAsync<ArgumentException>(() => service.SynthesizeAsync(message, "any-model"));
        }

        [Fact]
        public async Task SynthesizeAsync_ThrowsIncompatibleException_WhenModelHasMultiCodepointPhonemes()
        {
            var logger = Substitute.For<ILogger<PiperService>>();
            var service = new PiperService(logger);

            var testKey = "test_voice-incompatible-synth";
            var modelsDir = GetTestModelsDirectory();
            var targetDir = Path.Combine(modelsDir, testKey);

            Directory.CreateDirectory(targetDir);
            File.WriteAllText(Path.Combine(targetDir, $"{testKey}.onnx"), "dummy");
            File.WriteAllText(Path.Combine(targetDir, "model.json"), "{}");
            File.WriteAllText(Path.Combine(targetDir, $"{testKey}.onnx.json"), """
            {
                "phoneme_id_map": {
                    "aɪ": [161]
                }
            }
            """);

            try
            {
                var repoPiperDir = Path.Combine(Directory.GetCurrentDirectory(), "PenguinTwitchBot", "Data", "piper", "piper");
                var directPiperDir = Path.Combine(Directory.GetCurrentDirectory(), "Data", "piper", "piper");
                var piperDir = Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "PenguinTwitchBot", "Data", "piper"))
                    ? repoPiperDir
                    : directPiperDir;

                Directory.CreateDirectory(piperDir);
                var exeName = OperatingSystem.IsWindows() ? "piper.exe" : "piper";
                var dummyExe = Path.Combine(piperDir, exeName);
                var createdDummyExe = false;
                if (!File.Exists(dummyExe))
                {
                    File.WriteAllText(dummyExe, "dummy");
                    createdDummyExe = true;
                }

                try
                {
                    var ex = await Assert.ThrowsAsync<PiperVoiceIncompatibleException>(() =>
                        service.SynthesizeAsync("Hello world", testKey));
                    Assert.Equal(testKey, ex.ModelKey);
                    Assert.Contains("incompatible with the Piper native engine", ex.Message);
                }
                finally
                {
                    if (createdDummyExe && File.Exists(dummyExe))
                    {
                        File.Delete(dummyExe);
                    }
                }
            }
            finally
            {
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, true);
                }
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("../secrets")]
        [InlineData("en_US/../../x")]
        [InlineData(".hidden")]
        [InlineData("model name")]
        public void DeleteModel_RejectsUnsafeKeys(string key)
        {
            var service = new PiperService(Substitute.For<ILogger<PiperService>>());

            Assert.Equal(PiperModelDeleteResult.InvalidKey, service.DeleteModel(key));
        }

        [Fact]
        public void DeleteModel_ReturnsNotFound_WhenModelIsNotCached()
        {
            var service = new PiperService(Substitute.For<ILogger<PiperService>>());

            Assert.Equal(PiperModelDeleteResult.NotFound, service.DeleteModel("test_voice-never-downloaded"));
        }

        [Fact]
        public void CachedModels_ListsAndDeletesNestedAndFlatLayouts()
        {
            var service = new PiperService(Substitute.For<ILogger<PiperService>>());
            var modelsDir = GetTestModelsDirectory();
            var nestedKey = "test_voice-cache-nested";
            var flatKey = "test_voice-cache-flat";
            var nestedDir = Path.Combine(modelsDir, nestedKey);
            var flatOnnx = Path.Combine(modelsDir, $"{flatKey}.onnx");
            var flatJson = Path.Combine(modelsDir, $"{flatKey}.onnx.json");

            Directory.CreateDirectory(nestedDir);
            File.WriteAllText(Path.Combine(nestedDir, $"{nestedKey}.onnx"), "12345");
            File.WriteAllText(Path.Combine(nestedDir, "model.json"), "{}");
            File.WriteAllText(flatOnnx, "123");
            File.WriteAllText(flatJson, "{}");

            try
            {
                var cached = service.GetCachedModels();
                Assert.Equal(7, Assert.Single(cached, m => m.Key == nestedKey).SizeBytes);
                Assert.Equal(5, Assert.Single(cached, m => m.Key == flatKey).SizeBytes);

                Assert.Equal(PiperModelDeleteResult.Deleted, service.DeleteModel(nestedKey));
                Assert.Equal(PiperModelDeleteResult.Deleted, service.DeleteModel(flatKey));
                Assert.False(Directory.Exists(nestedDir));
                Assert.False(File.Exists(flatOnnx));
                Assert.False(File.Exists(flatJson));
                Assert.DoesNotContain(service.GetCachedModels(), m => m.Key == nestedKey || m.Key == flatKey);
            }
            finally
            {
                if (Directory.Exists(nestedDir)) Directory.Delete(nestedDir, true);
                if (File.Exists(flatOnnx)) File.Delete(flatOnnx);
                if (File.Exists(flatJson)) File.Delete(flatJson);
            }
        }

        private static VoiceModel RemoteModel(string key) => new()
        {
            Key = key,
            Files = new Dictionary<string, object>
            {
                [$"xx/{key}/{key}.onnx"] = new(),
                [$"xx/{key}/{key}.onnx.json"] = new(),
            },
        };

        private static Func<string, CancellationToken, Task<Stream>> ConfigFetcher(Dictionary<string, string> configs, List<string> requested) =>
            (path, _) =>
            {
                requested.Add(path);
                var key = configs.Keys.First(k => path.EndsWith($"{k}.onnx.json", StringComparison.Ordinal));
                return Task.FromResult<Stream>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(configs[key])));
            };

        [Fact]
        public async Task CheckRemoteCompatibility_FetchesOnlyTheConfigAndRemembersTheResult()
        {
            var cachePath = Path.Combine(Path.GetTempPath(), $"ptb-piper-compat-{Guid.NewGuid():N}.json");
            var requested = new List<string>();
            var configs = new Dictionary<string, string>
            {
                ["test_voice-remote-bad"] = """{"phoneme_id_map":{"a":[1],"aa":[2]}}""",
                ["test_voice-remote-good"] = """{"phoneme_id_map":{"a":[1],"b":[2]}}""",
            };
            try
            {
                var service = new PiperService(Substitute.For<ILogger<PiperService>>(), ConfigFetcher(configs, requested), cachePath);

                Assert.False(await service.CheckRemoteCompatibilityAsync(RemoteModel("test_voice-remote-bad")));
                Assert.True(await service.CheckRemoteCompatibilityAsync(RemoteModel("test_voice-remote-good")));
                Assert.False(await service.CheckRemoteCompatibilityAsync(RemoteModel("test_voice-remote-bad")));

                Assert.Equal(2, requested.Count);
                Assert.All(requested, p => Assert.EndsWith(".onnx.json", p));
                Assert.False(service.IsModelCompatible("test_voice-remote-bad"));
                Assert.True(service.IsModelCompatible("test_voice-remote-good"));

                var restarted = new PiperService(Substitute.For<ILogger<PiperService>>(), ConfigFetcher(configs, requested), cachePath);
                Assert.False(restarted.IsModelCompatible("test_voice-remote-bad"));
                Assert.True(restarted.IsModelCompatible("test_voice-never-checked"));
            }
            finally
            {
                if (File.Exists(cachePath)) File.Delete(cachePath);
            }
        }

        [Fact]
        public async Task ScanCatalogCompatibility_ChecksUnknownVoicesAndSurvivesFailures()
        {
            var cachePath = Path.Combine(Path.GetTempPath(), $"ptb-piper-compat-{Guid.NewGuid():N}.json");
            var requested = new List<string>();
            var configs = new Dictionary<string, string>
            {
                ["test_voice-scan-bad"] = """{"phoneme_id_map":{"ts":[1]}}""",
                ["test_voice-scan-good"] = """{"phoneme_id_map":{"t":[1]}}""",
            };
            var fetcher = ConfigFetcher(configs, requested);
            try
            {
                var service = new PiperService(
                    Substitute.For<ILogger<PiperService>>(),
                    (path, ct) => path.Contains("test_voice-scan-offline", StringComparison.Ordinal)
                        ? throw new HttpRequestException("offline")
                        : fetcher(path, ct),
                    cachePath);
                var catalog = new[] { "test_voice-scan-bad", "test_voice-scan-good", "test_voice-scan-offline" }
                    .ToDictionary(k => k, RemoteModel);

                await service.ScanCatalogCompatibilityAsync(catalog);

                Assert.False(service.IsModelCompatible("test_voice-scan-bad"));
                Assert.True(service.IsModelCompatible("test_voice-scan-good"));
                Assert.True(service.IsModelCompatible("test_voice-scan-offline"));

                requested.Clear();
                await service.ScanCatalogCompatibilityAsync(catalog);
                Assert.Empty(requested);
            }
            finally
            {
                if (File.Exists(cachePath)) File.Delete(cachePath);
            }
        }
    }
}
