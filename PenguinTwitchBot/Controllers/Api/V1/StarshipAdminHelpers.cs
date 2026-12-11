using PenguinTwitchBot.Bot.Commands.Games.Starship;

namespace PenguinTwitchBot.Controllers.Api.V1;

internal static class StarshipAdminHelpers
{
    internal static readonly SemaphoreSlim SettingsWriteLock = new(1, 1);

    internal static void ValidateStringList(IReadOnlyList<string>? values, string fieldName)
    {
        if (values == null) return;
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] == null)
            {
                throw new ArgumentException($"{fieldName} contains a null entry at index {i}.");
            }
        }
    }

    internal static void ValidateRewardProfile(StarshipRewardProfile profile, string label)
    {
        if (profile.Tiers == null) throw new ArgumentException($"{label}.Tiers cannot be null.");
        if (profile.FailureActions == null) throw new ArgumentException($"{label}.FailureActions cannot be null.");
        if (profile.Caps == null) throw new ArgumentException($"{label}.Caps cannot be null.");
        if (profile.LossRules == null) throw new ArgumentException($"{label}.LossRules cannot be null.");

        for (var i = 0; i < profile.Tiers.Count; i++)
        {
            var tier = profile.Tiers[i] ?? throw new ArgumentException($"{label}.Tiers[{i}] cannot be null.");
            if (tier.Rewards == null) throw new ArgumentException($"{label}.Tiers[{i}].Rewards cannot be null.");
            if (tier.Actions == null) throw new ArgumentException($"{label}.Tiers[{i}].Actions cannot be null.");
            if (tier.Rewards.Any(r => r == null)) throw new ArgumentException($"{label}.Tiers[{i}].Rewards cannot contain null entries.");
            if (tier.Actions.Any(a => a == null)) throw new ArgumentException($"{label}.Tiers[{i}].Actions cannot contain null entries.");
        }

        if (profile.FailureActions.Any(a => a == null)) throw new ArgumentException($"{label}.FailureActions cannot contain null entries.");
        if (profile.Caps.Any(c => c == null)) throw new ArgumentException($"{label}.Caps cannot contain null entries.");
        if (profile.LossRules.Any(r => r == null)) throw new ArgumentException($"{label}.LossRules cannot contain null entries.");
    }

    internal static void ValidateDraftCollections(StarshipEventDefinition draft)
    {
        if (draft.AllowedRoutes == null) throw new ArgumentException("AllowedRoutes cannot be null.");
        if (draft.AllowedSectors == null) throw new ArgumentException("AllowedSectors cannot be null.");
        if (draft.SubjectNames == null) throw new ArgumentException("SubjectNames cannot be null.");
        if (draft.Images == null) throw new ArgumentException("Images cannot be null.");
        if (draft.Choices == null) throw new ArgumentException("Choices cannot be null.");
        if (draft.Steps == null) throw new ArgumentException("Steps cannot be null.");

        ValidateStringList(draft.AllowedRoutes, "AllowedRoutes");
        ValidateStringList(draft.AllowedSectors, "AllowedSectors");
        ValidateStringList(draft.SubjectNames, "SubjectNames");
        ValidateStringList(draft.Images, "Images");
        if (draft.Choices.Any(c => c == null))
        {
            throw new ArgumentException("Choices cannot contain null entries.");
        }
        foreach (var step in draft.Steps)
        {
            if (step == null)
            {
                throw new ArgumentException("Steps cannot contain null entries.");
            }
            if (step.Choices == null)
            {
                throw new ArgumentException($"Step '{step.StepId}' choices cannot be null.");
            }
            if (step.Choices.Any(c => c == null))
            {
                throw new ArgumentException($"Step '{step.StepId}' choices cannot contain null entries.");
            }
        }
    }
}
