using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Commands;

namespace PenguinTwitchBot.Bot.Commands
{
    public interface ICommandCostService
    {
        /// <summary>Takes the command's point cost. Returns false, having taken nothing, when the viewer can't afford it.</summary>
        Task<bool> TryChargeAsync(BaseCommandProperties command, CommandEventArgs eventArgs, bool announce = true);

        Task RefundAsync(BaseCommandProperties command, CommandEventArgs eventArgs);
    }

    public class CommandCostService(
        IPointsSystem pointsSystem,
        IServiceBackbone serviceBackbone,
        ILogger<CommandCostService> logger) : ICommandCostService
    {
        public async Task<bool> TryChargeAsync(BaseCommandProperties command, CommandEventArgs eventArgs, bool announce = true)
        {
            if (!HasCost(command, eventArgs, out var pointTypeId)) return true;

            var pointType = await pointsSystem.GetPointTypeById(pointTypeId);
            if (pointType == null)
            {
                logger.LogWarning("Command {Command} costs a point type that no longer exists, so it was not charged", command.CommandName);
                return true;
            }

            if (await pointsSystem.RemovePointsFromUserByUserId(eventArgs.UserId, pointTypeId, command.Cost)) return true;

            if (announce)
            {
                await serviceBackbone.SendChatMessage(eventArgs.DisplayName, $"!{eventArgs.Command} costs {command.Cost:N0} {pointType.Name}, and you don't have enough.");
            }
            return false;
        }

        public async Task RefundAsync(BaseCommandProperties command, CommandEventArgs eventArgs)
        {
            if (!HasCost(command, eventArgs, out var pointTypeId)) return;
            if (await pointsSystem.GetPointTypeById(pointTypeId) == null) return;
            await pointsSystem.AddPointsByUserId(eventArgs.UserId, pointTypeId, command.Cost);
        }

        // Requests from the API have no Twitch user behind them, so there is nobody to charge.
        private static bool HasCost(BaseCommandProperties command, CommandEventArgs eventArgs, out Guid pointTypeId)
        {
            pointTypeId = command.PointTypeId ?? Guid.Empty;
            return command.Cost > 0 && pointTypeId != Guid.Empty && !eventArgs.SkipCost && !string.IsNullOrWhiteSpace(eventArgs.UserId);
        }
    }
}
