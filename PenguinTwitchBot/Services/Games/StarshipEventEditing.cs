using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using PenguinTwitchBot.Bot.Commands.Games.Starship;

namespace PenguinTwitchBot.Services.Games;

public static partial class StarshipEventEditing
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        WriteIndented = true,
        MaxDepth = 32,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonOptions), JsonOptions)!;
    public static T Convert<T>(object value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonOptions), JsonOptions)!;

    public static StarshipEventDefinition NewEvent(StarshipExpeditionSettings settings) => new(
        UniqueId("custom-event", settings), "New Event", "A discovery near {subject}.", [], "",
        "The crew recovers {loot}.", "The crew returns empty-handed.")
    {
        SortOrder = settings.EventCatalog.Count,
        SubjectStyle = "signal",
        ObjectKind = "beacon",
        RewardProfileId = "",
        StartStepId = "approach",
        Steps =
        [
            new()
            {
                StepId = "approach", Type = StarshipEventStepType.Vote, Prompt = "How should the crew investigate {subject}?",
                DefaultChoiceId = "investigate",
                Choices =
                [
                    new() { ChoiceId = "investigate", Label = "Investigate", NextStepId = "recovery" },
                    new() { ChoiceId = "pass", Label = "Continue on course", EndsWithoutReward = true, NextStepId = "pass" }
                ]
            },
            new() { StepId = "recovery", Type = StarshipEventStepType.End, Prompt = "The crew recovers {loot}." },
            new() { StepId = "pass", Type = StarshipEventStepType.End, Prompt = "The crew returns empty-handed." }
        ]
    };
    public static StarshipEventDefinition Duplicate(StarshipEventDefinition source, StarshipExpeditionSettings settings)
    {
        var copy = Copy(source);
        var slug = NonAlphanumericSlugRegex().Replace(source.EventType.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length == 0 || !char.IsAsciiLetterLower(slug[0])) slug = "event";
        slug = slug[..Math.Min(60, slug.Length)].TrimEnd('-');
        return copy with
        {
            EventType = UniqueId(slug + "-copy", settings),
            Title = source.Title[..Math.Min(94, source.Title.Length)] + " Copy",
            SortOrder = settings.EventCatalog.Count,
            RewardProfileId = source.RewardProfileId ?? settings.EventRewardProfileIds.GetValueOrDefault(source.EventType, ""),
            ShipFailureEffect = source.ShipFailureEffect ?? StarshipEventCatalog.GetDefaultShipFailureEffect(source.EventType)
        };
    }

    private static string UniqueId(string basis, StarshipExpeditionSettings settings)
    {
        var id = basis;
        for (var suffix = 2; settings.EventCatalog.Any(definition => string.Equals(definition.EventType, id, StringComparison.OrdinalIgnoreCase)); suffix++)
            id = $"{basis}-{suffix}";
        return id;
    }

    public static void ValidateDraft(StarshipExpeditionSettings settings, StarshipEventDefinition draft,
        string? originalId, StarshipRewardProfile? ownedProfile = null)
    {
        var candidate = Copy(settings);
        var index = originalId == null ? -1 : candidate.EventCatalog.FindIndex(definition => definition.EventType == originalId);
        if (originalId != null && index < 0) throw new ArgumentException("The event being edited no longer exists.");
        if (originalId != null && draft.EventType != originalId) throw new ArgumentException("Existing event IDs cannot be changed.");
        if (ownedProfile != null)
        {
            if (candidate.RewardProfiles.Any(profile => profile.Id == ownedProfile.Id)) throw new ArgumentException("The new reward profile ID already exists.");
            candidate.RewardProfiles.Add(Copy(ownedProfile));
        }
        if (index < 0) candidate.EventCatalog.Add(Copy(draft));
        else candidate.EventCatalog[index] = Copy(draft);
        StarshipExpeditionSettings.NormalizeAndValidate(candidate);
    }

    public static string Export(StarshipEventDefinition definition) => StarshipEventDocument.Write(definition);

    public static string ExportCatalog(StarshipExpeditionSettings settings) => StarshipEventDocument.WriteCatalog(settings);

    public static StarshipEventDefinition Import(string json, StarshipExpeditionSettings settings)
    {
        try
        {
            var definition = StarshipEventDocument.Read(json);
            ValidateShape(definition);
            var imported = Duplicate(definition, settings);
            var validationSettings = Copy(settings);
            if (!string.IsNullOrEmpty(imported.RewardProfileId) && !validationSettings.RewardProfiles.Any(profile => profile.Id == imported.RewardProfileId))
                validationSettings.RewardProfiles.Add(new StarshipRewardProfile { Id = imported.RewardProfileId, Name = "Imported profile reference" });
            ValidateDraft(validationSettings, imported, null);
            return imported;
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Event JSON is malformed or contains unsupported fields.", ex);
        }
        catch (InvalidDataException ex)
        {
            throw new ArgumentException(ex.Message, ex);
        }
    }

    /// <summary>Swaps the catalog for the file's events, keeping their IDs. Built-in events the file leaves out stay,
    /// and RouteChoice and StationStop always stay as they are, since catalog exports leave them out.</summary>
    public static List<StarshipEventDefinition> ReplaceAll(string json, StarshipExpeditionSettings settings)
    {
        try
        {
            var read = StarshipEventDocument.ReadMany(json);
            if (read.Any(definition => definition == null)) throw new ArgumentException("Event entry cannot be null.");
            var definitions = read.Where(definition => !StarshipEventCatalog.IsStructural(definition.EventType)).ToList();
            var duplicate = definitions.GroupBy(definition => definition.EventType, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
            if (duplicate != null) throw new ArgumentException($"The file has more than one event with the ID '{duplicate.Key}'.");

            var working = Copy(settings);
            working.EventCatalog = settings.EventCatalog
                .Where(existing => StarshipEventCatalog.IsBuiltIn(existing.EventType) &&
                    !definitions.Any(definition => string.Equals(definition.EventType, existing.EventType, StringComparison.OrdinalIgnoreCase)))
                .Select(Copy).ToList();
            foreach (var definition in definitions)
            {
                ValidateShape(definition);
                working.EventCatalog.Add(Copy(definition) with { SortOrder = working.EventCatalog.Count });
            }
            StarshipExpeditionSettings.NormalizeAndValidate(Copy(working));
            return working.EventCatalog;
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Event JSON is malformed or contains unsupported fields.", ex);
        }
        catch (InvalidDataException ex)
        {
            throw new ArgumentException(ex.Message, ex);
        }
    }

    public static IReadOnlyList<StarshipEventDefinition> ImportMany(string json, StarshipExpeditionSettings settings)
    {
        try
        {
            var definitions = StarshipEventDocument.ReadMany(json);
            if (definitions.Count == 1 && !json.Contains("\"events\"", StringComparison.Ordinal))
                return [Import(json, settings)];

            var workingSettings = Copy(settings);
            var importedList = new List<StarshipEventDefinition>(definitions.Count);
            foreach (var definition in definitions)
            {
                if (definition == null) throw new ArgumentException("Event entry cannot be null.");
                ValidateShape(definition);
                var needsDuplicateId = StarshipEventCatalog.IsBuiltIn(definition.EventType) ||
                    workingSettings.EventCatalog.Any(existing => string.Equals(existing.EventType, definition.EventType, StringComparison.OrdinalIgnoreCase));
                var candidate = needsDuplicateId
                    ? Duplicate(definition, workingSettings)
                    : Copy(definition) with { SortOrder = workingSettings.EventCatalog.Count };
                var validationSettings = Copy(workingSettings);
                if (!string.IsNullOrEmpty(candidate.RewardProfileId) && !validationSettings.RewardProfiles.Any(profile => profile.Id == candidate.RewardProfileId))
                    validationSettings.RewardProfiles.Add(new StarshipRewardProfile { Id = candidate.RewardProfileId, Name = "Imported profile reference" });
                ValidateDraft(validationSettings, candidate, null);
                workingSettings.EventCatalog.Add(candidate);
                importedList.Add(candidate);
            }
            return importedList;
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Event JSON is malformed or contains unsupported fields.", ex);
        }
        catch (InvalidDataException ex)
        {
            throw new ArgumentException(ex.Message, ex);
        }
    }

    private static void ValidateShape(StarshipEventDefinition definition)
    {
        if (definition.Choices == null || definition.Choices.Any(choice => choice == null) ||
            definition.SubjectNames == null || definition.Images == null || definition.LootByTier == null ||
            definition.AllowedRoutes == null || definition.AllowedSectors == null)
            throw new ArgumentException("Event lists and choices cannot be null.");
    }


    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumericSlugRegex();
}
