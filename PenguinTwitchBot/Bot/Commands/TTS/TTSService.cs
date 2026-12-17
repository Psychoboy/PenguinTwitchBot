using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Helpers;
using PenguinTwitchBot.Application.Alert.Notification;
using PenguinTwitchBot.Application.TTS;
using PenguinTwitchBot.Bot.Alerts;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Extensions;
using PenguinTwitchBot.Database.Repository;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.TextToSpeech.V1;
using KokoroSharp;
using System.Globalization;

namespace PenguinTwitchBot.Bot.Commands.TTS
{
    public class TTSService(
        IServiceBackbone serviceBackbone,
        ICommandHandler commandHandler,
        ILogger<TTSService> logger,
        IServiceScopeFactory scopeFactory,
        Application.Notifications.IPenguinDispatcher dispatcher,
        IWebHostEnvironment environment,
        ITTSPlayerService ttsPlayerService,
        IPiperService piperService,
        PenguinTwitchBot.Services.ITTSSettingsService ttsSettingsService,
        ITwitchService twitchService,
        IViewerFeature viewerFeature,
        PenguinTwitchBot.Bot.Commands.Moderation.IModeratorFilterService? moderatorFilterService = null
        ) : BaseCommandService(serviceBackbone, commandHandler, "TTSService", dispatcher), IHostedService, ITTSService
    {
        /// <summary>
        /// Kokoro voices loaded lazily from the NuGet-bundled voice files.
        /// Language code and sex are derived from the standard Kokoro prefix convention.
        /// If loading returns empty (e.g. before files exist), it will retry on subsequent requests.
        /// </summary>
        private static IReadOnlyList<RegisteredVoice>? _kokoroVoices;
        private static readonly Lock _kokoroVoicesLock = new();

        private static IReadOnlyList<RegisteredVoice> KokoroVoices
        {
            get
            {
                if (_kokoroVoices != null && _kokoroVoices.Count > 0)
                {
                    return _kokoroVoices;
                }

                lock (_kokoroVoicesLock)
                {
                    if (_kokoroVoices != null && _kokoroVoices.Count > 0)
                    {
                        return _kokoroVoices;
                    }

                    var voices = BuildKokoroVoices();
                    if (voices.Count > 0)
                    {
                        _kokoroVoices = voices;
                    }
                    return voices;
                }
            }
        }

        public override async Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            var command = CommandHandler.GetCommand(e.Command);
            if (command == null) return CommandResult.NoOp();
            if (!command.CommandProperties.CommandName.Equals("say")) return CommandResult.Ok();
            if (string.IsNullOrWhiteSpace(e.Arg)) return CommandResult.Ok();

            var userVoices = await GetUserRegisteredVoices(e.UserId);
            BaseVoice? voice = userVoices.Cast<BaseVoice>().ToList().RandomElementOrDefault();
            if (voice == null)
            {
                var registeredVoices = await GetRegisteredVoices();
                voice = registeredVoices.Cast<BaseVoice>().ToList().RandomElementOrDefault();
            }

            await SayMessage(voice, e.Name + " says " + e.Arg);
            return CommandResult.Ok();
        }

        public async Task SayMessage(BaseVoice? voice, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            if (moderatorFilterService != null)
            {
                if (!await moderatorFilterService.IsPermittedAsync(message))
                {
                    logger.LogWarning("TTS message rejected by moderator filter: {Message}", message);
                    return;
                }
            }
            else
            {
                try
                {
                    if (!await twitchService.WillBePermittedByAutomod(message))
                    {
                        logger.LogWarning("TTS message rejected by Twitch AutoMod: {Message}", message);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error checking Twitch AutoMod fallback; rejecting TTS message as unsafe.");
                    return;
                }
            }

            if (voice is null)
            {
                var voices = await GetRegisteredVoices();
                voice = voices.RandomElementOrDefault();
            }

            if (voice is null)
            {
                // No voices configured at all — attempt a smart locale-based default.
                voice = GetSystemFallbackVoice();
                if (voice is null)
                {
                    logger.LogError("No TTS voices configured and no Kokoro fallback voice is available; skipping TTS.");
                    return;
                }

                logger.LogWarning(
                    "No voices configured for TTS. " +
                    "Falling back to Kokoro voice '{VoiceId}' derived from system locale '{Locale}'. " +
                    "Please add voices via the Voices page to suppress this warning.",
                    voice.Name, CultureInfo.CurrentCulture.Name);
            }

            logger.LogInformation("Queueing TTS with voice {Voice} {Type} and message: {Message}", voice.Name, voice.Type, message);
            var request = new TTSRequest
            {
                Message = message,
                RegisteredVoice = voice
            };
            await dispatcher.Publish(new TTSCreateNotification(request));
        }

        public Task<string> PreviewVoice(BaseVoice voice) => PreviewVoice(voice, null);

        public async Task<string> PreviewVoice(BaseVoice voice, string? text)
        {
            var previewText = string.IsNullOrWhiteSpace(text) ? $"This is a preview of the {voice.Name} voice." : text.Trim();
            var request = new TTSRequest
            {
                Message = previewText,
                RegisteredVoice = voice
            };

            var fileName = await ttsPlayerService.CreateTTSFile(request);
            if (string.IsNullOrEmpty(fileName)) return string.Empty;

            if (File.Exists(Path.Combine("wwwroot", "tts", $"{fileName}.wav")))
            {
                return $"/tts/{fileName}.wav";
            }

            if (File.Exists(Path.Combine("wwwroot", "tts", $"{fileName}.mp3")))
            {
                return $"/tts/{fileName}.mp3";
            }

            return $"/tts/{fileName}";
        }

        public void DeleteTTSFile(string fileNameOrRelativeUrl)
        {
            ttsPlayerService.DeleteTTSFile(fileNameOrRelativeUrl);
        }

        public async Task<BaseVoice?> GetRandomVoice()
        {
            var voices = await GetRegisteredVoices();
            return voices.RandomElementOrDefault();
        }

        public async Task<BaseVoice?> GetRandomVoice(string name)
        {
            var userVoices = await GetVoicesByName(name);
            if (userVoices.Count > 0)
            {
                return userVoices.RandomElementOrDefault();
            }

            var registeredVoices = await GetRegisteredVoices();
            return registeredVoices.RandomElementOrDefault();
        }

        /// <summary>
        /// Returns voices available to browse and register in the UI.
        /// Kokoro voices are always included (offline, no credentials needed).
        /// Pass <paramref name="includeGoogle"/> = true to also fetch live Google voices
        /// (requires configured Google credentials).
        /// </summary>
        public async Task<List<RegisteredVoice>> GetAllVoices(bool includeGoogle = false)
        {
            var voiceList = new List<RegisteredVoice>(KokoroVoices);

            if (!includeGoogle) return voiceList;

            try
            {
                voiceList.AddRange(await FetchGoogleVoicesAsync());
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to load Google TTS voices. Check your Google credentials configuration.");
            }

            return voiceList;
        }

        public async Task<List<RegisteredVoice>> FetchGoogleVoicesAsync()
        {
            var credentials = await environment.LoadGoogleCredentialAsync();
            var builder = new TextToSpeechClientBuilder
            {
                Credential = credentials
            };
            var tts = await builder.BuildAsync();
            var gvoices = await tts.ListVoicesAsync("");
            return gvoices.Voices.Select(x => new RegisteredVoice
            {
                Type = RegisteredVoice.VoiceType.Google,
                Name = x.Name,
                LanguageCode = x.LanguageCodes.First(),
                Sex = (RegisteredVoice.SexType)x.SsmlGender
            }).ToList();
        }

        // ITTSService keeps the original signature for compatibility; defaults to Kokoro-only.
        async Task<List<RegisteredVoice>> ITTSService.GetAllVoices() => await GetAllVoices(includeGoogle: false);

        public async Task RegisterVoice(RegisteredVoice voice)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var voiceExists = await db.RegisteredVoices.Find(x => x.Name.Equals(voice.Name)).FirstOrDefaultAsync();
            if (voiceExists != null)
            {
                logger.LogWarning("{Name} voice already exists.", LogSanitizer.Clean(voice.Name));
                return;
            }
            await db.RegisteredVoices.AddAsync(voice);
            await db.SaveChangesAsync();
        }

        public async Task DeleteRegisteredVoice(RegisteredVoice voice)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.RegisteredVoices.Remove(voice);
            await db.SaveChangesAsync();
        }

        public async Task RegisterUserVoice(UserRegisteredVoice voice)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await db.UserRegisteredVoices.AddAsync(voice);
            await db.SaveChangesAsync();
        }

        public async Task DeleteRegisteredUserVoice(UserRegisteredVoice voice)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            db.UserRegisteredVoices.Remove(voice);
            await db.SaveChangesAsync();
        }

        public async Task<List<RegisteredVoice>> GetRegisteredVoices()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return (await db.RegisteredVoices.GetAllAsync()).ToList();
        }

        public async Task<List<UserRegisteredVoice>> GetUserRegisteredVoices()
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return (await db.UserRegisteredVoices.GetAllAsync()).ToList();
        }

        public async Task<List<UserRegisteredVoice>> GetUserRegisteredVoices(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return [];
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            return await db.UserRegisteredVoices.Find(x => x.UserId == userId).ToListAsync();
        }

        private async Task<List<UserRegisteredVoice>> GetVoicesByName(string name)
        {
            // Voices saved under a name that isn't a Twitch account are only reachable by that name.
            var normalized = UsernameNormalizer.Normalize(name);
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var named = await db.UserRegisteredVoices.Find(x => x.UserId == "" && x.Username == normalized).ToListAsync();
                if (named.Count > 0) return named;
            }

            return await GetUserRegisteredVoices(await viewerFeature.GetCurrentUserId(name) ?? string.Empty);
        }

        public override async Task Register()
        {
            await RegisterDefaultCommand("say", this, ModuleName);
            logger.LogInformation("Registered commands for {ModuleName}", ModuleName);
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting {Module}", ModuleName);
            return Register();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopped {Module}", ModuleName);
            return Task.CompletedTask;
        }

        // ─── Kokoro voice catalogue ───────────────────────────────────────────────

        /// <summary>
        /// Picks the best fallback Kokoro voice based on the system locale.
        /// Falls back to <c>af_heart</c> if nothing matches.
        /// </summary>
        private RegisteredVoice? GetSystemFallbackVoice()
        {
            var culture = CultureInfo.CurrentCulture.TwoLetterISOLanguageName;
            var region = CultureInfo.CurrentCulture.Name;

            string voiceId = culture switch
            {
                "en" when region.StartsWith("en-GB", StringComparison.OrdinalIgnoreCase) => "bf_emma",
                "en" => "af_heart",
                "es" => "ef_dora",
                "fr" => "ff_siwis",
                "hi" => "hf_alpha",
                "it" => "if_sara",
                "pt" => "pf_dora",
                "ja" => "jf_alpha",
                "zh" => "zf_xiaobei",
                _    => "af_heart"
            };

            return KokoroVoices.FirstOrDefault(v => v.Name == voiceId)
                   ?? KokoroVoices.FirstOrDefault(v => v.Name == "af_heart")
                   ?? KokoroVoices.FirstOrDefault();
        }

        /// <summary>
        /// Reads voices directly from <see cref="KokoroVoiceManager"/> (loaded from bundled .npy files)
        /// and derives language code and sex from the standard Kokoro prefix convention:
        /// <c>{lang}{gender}_{name}</c> e.g. <c>af_heart</c> = American Female "heart".
        /// New voices added in future KokoroSharp package updates are automatically discovered.
        /// </summary>
        private static List<RegisteredVoice> BuildKokoroVoices()
        {
            // Ensure the voice files are loaded from the NuGet-bundled "voices/" folder.
            // This is fast (just reads .npy filenames, no model/ONNX needed).
            if (KokoroVoiceManager.Voices.Count == 0)
            {
                try { KokoroVoiceManager.LoadVoicesFromPath(); }
                catch (DirectoryNotFoundException) { /* voices folder not present yet; return empty */ }
            }

            return KokoroVoiceManager.Voices
                .Where(kv => IsStandardVoiceName(kv.Name))
                .Select(kv => new RegisteredVoice
                {
                    Type = RegisteredVoice.VoiceType.Kokoro,
                    Name = kv.Name,
                    LanguageCode = ResolveLanguageCode(kv.Name),
                    Sex = ResolveSex(kv.Name)
                })
                .OrderBy(v => v.LanguageCode)
                .ThenBy(v => v.Sex)
                .ThenBy(v => v.Name)
                .ToList();
        }

        /// <summary>
        /// Validates that the voice name adheres to the standard named Kokoro format (e.g. <c>af_heart</c>)
        /// and excludes raw numbered speaker IDs from experimental datasets (e.g. <c>zm_009</c>, <c>zf_001</c>).
        /// </summary>
        private static bool IsStandardVoiceName(string voiceName)
        {
            if (string.IsNullOrWhiteSpace(voiceName)) return false;
            var parts = voiceName.Split('_', 2);
            if (parts.Length != 2 || parts[0].Length != 2 || parts[1].Length == 0) return false;

            // Standard voices use named identifiers (letters only); numbered voices are experimental raw speaker IDs
            return !parts[1].Any(char.IsDigit);
        }

        /// <summary>
        /// Derives the BCP-47 language code from a Kokoro voice name prefix.
        /// Convention: first character = language (a=American English, b=British English,
        /// e=Spanish, f=French, h=Hindi, i=Italian, p=Portuguese, j=Japanese, z=Mandarin).
        /// </summary>
        private static string ResolveLanguageCode(string voiceName) =>
            voiceName.Length >= 2
                ? voiceName[0] switch
                {
                    'a' => "en-US",
                    'b' => "en-GB",
                    'e' => "es",
                    'f' => "fr",
                    'h' => "hi",
                    'i' => "it",
                    'p' => "pt",
                    'j' => "ja",
                    'z' => "zh",
                    _   => "en-US"
                }
                : "en-US";

        /// <summary>
        /// Derives the sex from a Kokoro voice name prefix.
        /// Convention: second character = gender (f=Female, m=Male).
        /// </summary>
        private static RegisteredVoice.SexType ResolveSex(string voiceName) =>
            voiceName.Length >= 2
                ? voiceName[1] switch
                {
                    'f' => RegisteredVoice.SexType.Female,
                    'm' => RegisteredVoice.SexType.Male,
                    _   => RegisteredVoice.SexType.None
                }
                : RegisteredVoice.SexType.None;

        // ─── Piper TTS Catalogue & Methods ────────────────────────────────────────

        public async Task<List<RegisteredVoice>> GetPiperVoices()
        {
            var pVoices = await piperService.GetVoicesAsync();
            return pVoices.Select(p => new RegisteredVoice
            {
                Type = BaseVoice.VoiceType.Piper,
                Name = p.Key,
                LanguageCode = p.LanguageCode,
                Sex = p.Sex
            }).ToList();
        }

        public bool IsPiperVoiceDownloaded(string modelKey)
        {
            return piperService.IsModelDownloaded(modelKey);
        }

        public bool IsPiperVoiceCompatible(string modelKey)
        {
            return piperService.IsModelCompatible(modelKey);
        }

        // ─── Kokoro Thread Settings ───────────────────────────────────────────────

        public async Task<int> GetKokoroThreads()
        {
            return await ttsSettingsService.GetKokoroThreadsAsync(2);
        }

        public async Task SetKokoroThreads(int threads)
        {
            await ttsSettingsService.SetKokoroThreadsAsync(threads);
            await ttsPlayerService.ReloadKokoroSettingsAsync();
        }
    }
}
