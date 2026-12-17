using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Models;

namespace PenguinTwitchBot.Bot.Commands.Fishing
{
    public interface IFishingAnalyticsService
    {
        Task<FishingSimulationResult> SimulateFishing(int iterations, List<Guid> shopItemIds);
        Task<Dictionary<Guid, FishProbability>> CalculateCatchProbabilities(List<Guid> shopItemIds);
        Task<Dictionary<Guid, FishProbability>> CalculateCatchProbabilities(bool useBoostMode, double boostModeMultiplier, List<Guid> shopItemIds);
        Task<RarityProbability> CalculateRarityProbabilities(bool useBoostMode, double boostModeMultiplier, List<Guid> shopItemIds);
        Task<Dictionary<string, int>> CalculateRecommendedPricing(int targetWeeksForEndgame = 26);
        Task<FishingCheckup> GetCheckup();
        Task<FishingWhatIf> TryOdds(FishingOdds? odds);
        Task<FishingPricingPlan> PlanPricing(FishingPricingSettings pricingSettings);
    }
}
