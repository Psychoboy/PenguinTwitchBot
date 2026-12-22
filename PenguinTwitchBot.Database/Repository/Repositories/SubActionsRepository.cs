using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace PenguinTwitchBot.Database.Repository.Repositories
{
    public class SubActionsRepository : GenericRepository<SubActionType>, ISubActionsRepository
    {
        public SubActionsRepository(ApplicationDbContext context) : base(context)
        {
        }
    }

    // Custom JsonTypeInfoResolver for SubActionType polymorphism
    // Automatically discovers all SubActionType derived classes via reflection
    public class SubActionTypeResolver : DefaultJsonTypeInfoResolver
    {
        private static readonly Lazy<IReadOnlyList<JsonDerivedType>> _derivedTypes = new(() =>
        {
            var baseType = typeof(SubActionType);
            var assembly = baseType.Assembly;

            return assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && baseType.IsAssignableFrom(t) && t != baseType)
                .OrderBy(t => t.Name) // Consistent ordering
                .Select(t =>
                {
                    // Extract discriminator name from type name (e.g., "AlertType" -> "Alert")
                    var discriminator = t.Name.EndsWith("Type")
                        ? t.Name[..^4] // Remove "Type" suffix
                        : t.Name;
                    return new JsonDerivedType(t, discriminator);
                })
                .ToList();
        }, LazyThreadSafetyMode.ExecutionAndPublication);

        private static readonly Lazy<HashSet<string>> _discriminators = new(() =>
            _derivedTypes.Value.Select(d => (string)d.TypeDiscriminator!).ToHashSet(StringComparer.Ordinal));

        public static bool IsKnownDiscriminator(string discriminator) => _discriminators.Value.Contains(discriminator);

        public override JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options)
        {
            JsonTypeInfo jsonTypeInfo = base.GetTypeInfo(type, options);

            Type baseType = typeof(SubActionType);
            if (jsonTypeInfo.Type == baseType)
            {
                // Create a new JsonPolymorphismOptions for each JsonTypeInfo instance
                jsonTypeInfo.PolymorphismOptions = new JsonPolymorphismOptions
                {
                    TypeDiscriminatorPropertyName = "$type",
                    IgnoreUnrecognizedTypeDiscriminators = true,
                    UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization
                };

                // Add all discovered derived types
                foreach (var derivedType in _derivedTypes.Value)
                {
                    jsonTypeInfo.PolymorphismOptions.DerivedTypes.Add(derivedType);
                }
            }

            return jsonTypeInfo;
        }
    }

    /// <summary>Drops nested sub-actions whose type was removed from the bot, so stored If/Else actions still load.</summary>
    public sealed class SkipRemovedSubActionsConverter : JsonConverter<List<SubActionType>>
    {
        public override List<SubActionType> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var list = new List<SubActionType>();
            using var document = JsonDocument.ParseValue(ref reader);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return list;
            }

            foreach (var element in document.RootElement.EnumerateArray())
            {
                if (element.ValueKind == JsonValueKind.Object &&
                    element.TryGetProperty("$type", out var discriminator) &&
                    discriminator.ValueKind == JsonValueKind.String &&
                    !SubActionTypeResolver.IsKnownDiscriminator(discriminator.GetString()!))
                {
                    continue;
                }

                if (element.Deserialize<SubActionType>(options) is { } subAction)
                {
                    list.Add(subAction);
                }
            }

            return list;
        }

        public override void Write(Utf8JsonWriter writer, List<SubActionType> value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (var subAction in value)
            {
                JsonSerializer.Serialize(writer, subAction, options);
            }
            writer.WriteEndArray();
        }
    }
}
