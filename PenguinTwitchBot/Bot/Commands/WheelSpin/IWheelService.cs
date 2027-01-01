using PenguinTwitchBot.Database.Bot.Models.Wheel;

namespace PenguinTwitchBot.Bot.Commands.WheelSpin
{
    public interface IWheelService
    {
        Task AddWheel(Wheel wheel);
        Task DeleteProperties(List<WheelProperty> properties);
        Task DeleteWheel(Wheel wheel);
        Task<List<Wheel>> GetWheels();
        void HideWheel();
        Task SaveWheel(Wheel wheel);
        Task OpenNameWheel();
        Task ShowNameWheel();
        Task<bool> ShowWheel(Wheel wheel);
        Task<bool> SpinWheel();
        Task ValidateAndProcessWinner(int index);
        Task SpinNameWheel();
        void CloseNameWheel();
        Task ResetWinners(Guid wheelId);
        Task<WheelSpinSettings> GetSettings();
        Task SaveSettings(WheelSpinSettings settings);
    }
}
