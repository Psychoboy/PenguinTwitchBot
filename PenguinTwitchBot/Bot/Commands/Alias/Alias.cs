using PenguinTwitchBot.Bot.Commands.Alias.Requests;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Features;

namespace PenguinTwitchBot.Bot.Commands.Alias
{
    public class Alias(
        Application.Notifications.IPenguinDispatcher dispatcher,
        IServiceBackbone serviceBackbone,
        ILogger<Alias> logger,
        ICommandHandler commandHandler,
        IFeatureRuntimeCoordinator featureRuntimeCoordinator) : BaseCommandService(serviceBackbone, commandHandler, "Alias", dispatcher), IAlias, IHostedService
    {
        private bool IsFeatureEnabled() => featureRuntimeCoordinator.IsEnabled(FeatureKeys.Alias);

        public async Task<List<AliasModel>> GetAliasesAsync()
        {
            return (await dispatcher.Send(new GetAliases())).ToList();
        }

        public Task<AliasModel?> GetAliasAsync(Guid id)
        {
            return dispatcher.Send(new GetAliasById(id));
        }

        public Task CreateOrUpdateAliasAsync(AliasModel alias)
        {
            if (alias.Id == Guid.Empty)
            {
                return dispatcher.Send(new CreateAlias(alias));
            }
            else
            {
                return dispatcher.Send(new UpdateAlias(alias));
            }
        }

        public Task DeleteAliasAsync(AliasModel alias)
        {
            return dispatcher.Send(new DeleteAlias(alias));
        }

        public async Task<bool> RunCommand(CommandEventArgs e)
        {
            if (!IsFeatureEnabled()) return false;
            if (await IsAlias(e))
            {
                e.FromAlias = true;
                await ServiceBackbone.RunCommand(e);
                return true;
            }
            return false;
        }

        public override Task<CommandResult> OnCommand(object? sender, CommandEventArgs e)
        {
            return Task.FromResult(CommandResult.Ok());
        }

        public async Task<bool> CommandExists(string alias)
        {
            return await dispatcher.Send(new GetAliasByName(alias)) != null;
        }

        private async Task<bool> IsAlias(CommandEventArgs e)
        {
            if (e.FromAlias) return false; //Prevents endless recursion

            var alias = await dispatcher.Send(new GetAliasByName(e.Command));
            if (alias != null)
            {
                e.Command = alias.CommandName;
                return true;
            }
            return false;
        }

        public override Task Register()
        {
            return Task.CompletedTask;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Starting Alias Service");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Stopping Alias Service");
            return Task.CompletedTask;
        }
    }
}
