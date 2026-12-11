using PenguinTwitchBot.Models.Api.V1;
using System.Text.Json;
using PenguinTwitchBot.Database.Bot.Actions.SubActions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.UI;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;

namespace PenguinTwitchBot.Controllers.Api.V1;

internal static class ActionsAdminHelpers
{
    internal static SubActionType CreateConcreteSubAction(
        SubActionTypes type,
        int index,
        string text,
        bool enabled,
        Guid? id = null,
        Dictionary<string, object?>? properties = null,
        bool overrideEnabledFromOuter = true)
    {
        var clrType = SubActionRegistry.GetSubActionType(type) ?? typeof(SendMessageType);
        var instance = (SubActionType)Activator.CreateInstance(clrType)!;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            instance.Id = id.Value;
        }

        instance.Index = index;
        instance.SubActionTypes = type;
        instance.Text = text;
        instance.Enabled = enabled;

        if (properties != null && instance is ISubActionUIProvider uiProvider)
        {
            var coerced = CoercePropertiesForInstance(instance, properties);
            uiProvider.SetValues(coerced);
        }

        instance.Index = index;
        instance.SubActionTypes = type;
        if (overrideEnabledFromOuter)
        {
            instance.Enabled = enabled;
        }

        if (instance is PlaySoundType playSound && string.IsNullOrWhiteSpace(playSound.File) && !string.IsNullOrWhiteSpace(text))
        {
            playSound.File = text.Trim();
        }

        return instance;
    }

    internal static Dictionary<string, object?> CoercePropertiesForInstance(
        SubActionType instance,
        Dictionary<string, object?> properties)
    {
        var clrType = instance.GetType();
        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, rawVal) in properties)
        {
            var prop = clrType.GetProperty(key, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
            var targetKey = prop?.Name ?? key;
            if (rawVal == null || prop == null)
            {
                result[targetKey] = rawVal;
                continue;
            }

            var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
            result[targetKey] = CoerceValueToType(rawVal, targetType);
        }

        return result;
    }

    internal static object? CoerceValueToType(object rawVal, Type targetType)
    {
        if (targetType.IsInstanceOfType(rawVal))
            return rawVal;

        try
        {
            if (targetType == typeof(float))
            {
                if (rawVal is int or long or double or decimal)
                    return Convert.ToSingle(rawVal);
                if (rawVal is string s && float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f))
                    return f;
            }
            else if (targetType == typeof(double))
            {
                if (rawVal is int or long or float or decimal)
                    return Convert.ToDouble(rawVal);
                if (rawVal is string s && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d))
                    return d;
            }
            else if (targetType == typeof(int))
            {
                if (rawVal is long or float or double or decimal)
                    return Convert.ToInt32(rawVal);
                if (rawVal is string s && int.TryParse(s, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var i))
                    return i;
            }
            else if (targetType == typeof(bool))
            {
                if (rawVal is string s && bool.TryParse(s, out var b))
                    return b;
            }
            else if (targetType == typeof(Guid))
            {
                if (rawVal is string s && Guid.TryParse(s, out var g))
                    return g;
            }
        }
        catch
        {
            // Leave raw value for provider's own SetValues / Validate to handle
        }

        return rawVal;
    }

    internal static Dictionary<string, object?>? ConvertJsonElementDictionary(Dictionary<string, JsonElement>? raw)
    {
        if (raw == null || raw.Count == 0) return null;
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, el) in raw)
        {
            dict[key] = ConvertJsonElement(el);
        }
        return dict;
    }

    internal static object? ConvertJsonElement(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => el.TryGetInt32(out var i) ? i : el.TryGetInt64(out var l) ? l : el.GetDouble(),
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => el.GetRawText(),
    };

    internal static ActionSubActionDto MapSubAction(SubActionType s)
    {
        var props = s is ISubActionUIProvider uiProvider ? uiProvider.GetValues() : null;
        var displayText = string.IsNullOrEmpty(s.Text) && s is PlaySoundType ps ? ps.File : s.Text;
        IReadOnlyList<ActionSubActionDto>? trueSubs = null;
        IReadOnlyList<ActionSubActionDto>? falseSubs = null;
        if (s is LogicIfElseType ifElse)
        {
            trueSubs = (ifElse.TrueSubActions ?? []).OrderBy(c => c.Index).Select(MapSubAction).ToList();
            falseSubs = (ifElse.FalseSubActions ?? []).OrderBy(c => c.Index).Select(MapSubAction).ToList();
        }
        return new ActionSubActionDto(s.Id, s.Index, s.SubActionTypes.ToString(), displayText, s.Enabled, props, trueSubs, falseSubs);
    }

    internal static ActionTriggerDto MapTrigger(TriggerType t) =>
        new(t.Id, t.Name, t.Type.ToString(), t.Configuration, t.Enabled, t.TimerGroupId, t.CommandId, t.DefaultCommandId, t.KeywordId);

    internal static ActionDetailDto MapAction(ActionType a) =>
        new(
            a.Id,
            a.Name,
            a.Group,
            a.Enabled,
            a.RandomAction,
            a.ConcurrentAction,
            a.OnlineOnly,
            a.QueueName,
            (a.Triggers ?? []).Select(MapTrigger).ToList(),
            (a.SubActions ?? []).OrderBy(s => s.Index).Select(MapSubAction).ToList(),
            (a.CatchSubActions ?? []).OrderBy(s => s.Index).Select(MapSubAction).ToList());
}
