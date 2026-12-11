using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace PenguinTwitchBot.Services;

public static class OpenApiSetup
{
    public const string DocumentName = "v1";
    private const string ApiPrefix = "api/v1/";

    public static IServiceCollection AddPtbOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(DocumentName, options =>
        {
            options.ShouldInclude = description =>
                description.RelativePath?.StartsWith(ApiPrefix, StringComparison.OrdinalIgnoreCase) == true;
            options.AddSchemaTransformer((schema, context, _) =>
            {
                DropNumericStringAlternative(schema);
                MarkRequiredProperties(schema, context.JsonTypeInfo);
                return Task.CompletedTask;
            });
        });

    // The web JSON defaults accept numbers sent as strings, which would otherwise type every number as `number | string`.
    internal static void DropNumericStringAlternative(OpenApiSchema schema)
    {
        if (schema.Type is { } type
            && type.HasFlag(JsonSchemaType.String)
            && (type.HasFlag(JsonSchemaType.Integer) || type.HasFlag(JsonSchemaType.Number)))
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }
    }

    // Every property is always serialized (nulls included), so all are required except constructor parameters with a default.
    internal static void MarkRequiredProperties(OpenApiSchema schema, JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object || schema.Properties is not { Count: > 0 })
        {
            return;
        }

        foreach (var property in typeInfo.Properties)
        {
            if (!schema.Properties.ContainsKey(property.Name))
            {
                continue;
            }

            schema.Required ??= new HashSet<string>();
            if (property.AssociatedParameter is { HasDefaultValue: true })
            {
                schema.Required.Remove(property.Name);
            }
            else
            {
                schema.Required.Add(property.Name);
            }
        }

        if (schema.Required is { Count: 0 })
        {
            schema.Required = null;
        }
    }
}
