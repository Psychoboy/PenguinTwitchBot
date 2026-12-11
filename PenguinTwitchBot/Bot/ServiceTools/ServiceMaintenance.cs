using PenguinTwitchBot.Bot.Commands;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.TwitchServices;

namespace PenguinTwitchBot.Bot.ServiceTools
{
    public class ServiceMaintenance(IServiceScopeFactory scopeFactory) : IServiceMaintenance
    {
        public async Task RestartService(Type serviceType)
        {
            var source = new CancellationTokenSource();
            var token = source.Token;
            using var scope = scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService(serviceType);
            if (serviceType == typeof(ITwitchWebsocketHostedService))
            {
                var wsService = (ITwitchWebsocketHostedService)service;
                await wsService.Reconnect();
                return;
            }
#pragma warning disable CS8600 // Converting null literal or possible null value to non-nullable type.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
            var method = service.GetType().GetMethod("StopAsync");
            if (method != null)
            {
                await (Task)method.Invoke(service, new object[] { token });
            }
            if(serviceType == typeof(IDiscordService))
            {
                // Time to disconnect from discord
                await Task.Delay(5000);
            }
            method = service.GetType().GetMethod("StartAsync");
            if (method != null)
            {
                await (Task)method.Invoke(service, new object[] { token });
            }

#pragma warning restore CS8602 // Dereference of a possibly null reference.
#pragma warning restore CS8600 // Converting null literal or possible null value to non-nullable type.
        }
    }
}
