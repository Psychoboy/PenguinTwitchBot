using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Bot.Commands.Features;
using PenguinTwitchBot.Bot.Queues;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public partial class FishingGiveItemToPlayerHandler(
        IFishingInventoryService fishingInventoryService,
        IFishingShopService fishingShopService,
        IViewerFeature viewerFeature,
        ILogger<FishingGiveItemToPlayerHandler> logger) : SubActionHandlerBase<FishingGiveItemToPlayerType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.FishingGiveItemToPlayer;

        protected override async Task<SubActionResult> ExecuteTypedAsync(FishingGiveItemToPlayerType giveItem, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context = null, int subActionIndex = -1)
        {
            var targetName = VariableReplacer.ReplaceVariables(giveItem.TargetName, variables).Trim();
            if (string.IsNullOrWhiteSpace(targetName))
            {
                return SubActionResult.UserFacingFailure(giveItem, "Target User is required.");
            }

            if (!giveItem.ShopItemId.HasValue || giveItem.ShopItemId.Value == Guid.Empty)
            {
                return SubActionResult.Failure(giveItem, "A fishing item is required");
            }

            var targetViewer = TryGetUserId(giveItem.TargetName, targetName, out var targetUserIdInput)
                ? await viewerFeature.GetViewerByUserId(targetUserIdInput)
                : await viewerFeature.GetViewerByUserName(targetName);
            if (targetViewer == null)
            {
                return SubActionResult.UserFacingFailure(giveItem, "Target user not found: {0}", targetName);
            }

            var targetUserId = targetViewer.UserId;
            await fishingInventoryService.GiveItemToUser(targetUserId, giveItem.ShopItemId.Value);

            var shopItemName = giveItem.ShopItemName;
            if (string.IsNullOrWhiteSpace(shopItemName))
            {
                var shopItems = await fishingShopService.GetAllShopItems();
                shopItemName = shopItems.FirstOrDefault(item => item.Id == giveItem.ShopItemId.Value)?.Name ?? $"Item #{giveItem.ShopItemId.Value}";
            }

            logger.LogInformation(
                "Fishing sub action granted item {ItemName} (ID: {ItemId}) to user {Username} ({UserId})",
                shopItemName,
                giveItem.ShopItemId.Value,
                targetViewer.Username,
                targetUserId);

            context?.LogMessage(
                subActionIndex,
                $"Gave fishing item '{shopItemName}' (ID: {giveItem.ShopItemId.Value}) to user '{targetViewer.Username}' ({targetUserId}).");

            return SubActionResult.Completed();
        }

        public const string UserIdPrefix = "id:";

        internal static bool TryGetUserId(string? template, string resolved, out string userId)
        {
            if (resolved.StartsWith(UserIdPrefix, StringComparison.OrdinalIgnoreCase))
            {
                userId = resolved[UserIdPrefix.Length..].Trim();
                return true;
            }

            userId = resolved;
            return UserIdTemplate().IsMatch(template?.Trim() ?? string.Empty);
        }

        [System.Text.RegularExpressions.GeneratedRegex("^%[a-z]*_?user_?id%$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
        private static partial System.Text.RegularExpressions.Regex UserIdTemplate();
    }
}
