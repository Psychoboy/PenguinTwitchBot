
namespace PenguinTwitchBot.Bot.ServiceTools
{
    public interface IServiceMaintenance
    {
        Task RestartService(Type serviceType);
    }
}