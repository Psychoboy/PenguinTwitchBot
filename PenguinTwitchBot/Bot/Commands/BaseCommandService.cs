using PenguinTwitchBot.Application.ChatMessage.Notifications;
using PenguinTwitchBot.Application.Notifications;
using PenguinTwitchBot.Bot.Core;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Database.Bot.Models.Commands;

namespace PenguinTwitchBot.Bot.Commands
{
    public abstract class BaseCommandService : IBaseCommandService //: IHostedService
    {
        protected ICommandHandler CommandHandler { get; }
        public string ModuleName { get; private set; }

        protected IPenguinDispatcher dispatcher;

        protected BaseCommandService(IServiceBackbone serviceBackbone, ICommandHandler commandHandler, string moduleName, IPenguinDispatcher dispatcher)
        {
            ServiceBackbone = serviceBackbone;
            serviceBackbone.CommandEvent += OnWhisperCommandAsync;
            CommandHandler = commandHandler;
            ModuleName = moduleName;
            this.dispatcher = dispatcher;
        }

        protected IServiceBackbone ServiceBackbone { get; }

        public async Task SendChatMessage(string message, bool sourceOnly = true)
        {
            await ServiceBackbone.SendChatMessage(message, sourceOnly);
        }

        public async Task SendChatMessage(string name, string message, bool sourceOnly = true)
        {
            await ServiceBackbone.SendChatMessage(name, message, sourceOnly);
        }

        public async Task RespondWithMessage(CommandEventArgs e, string message, bool sourceOnly = true)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            message = message.TrimStart('!').Trim();
            if (string.IsNullOrWhiteSpace(message)) return;

            if (string.IsNullOrWhiteSpace(e.MessageId))
            {
                await ServiceBackbone.SendChatMessage(e.DisplayName, message, sourceOnly);
            }
            else
            {
                await dispatcher.Publish(new ReplyToMessage(e.DisplayName, e.MessageId, message, sourceOnly));
            }
        }

        private async Task OnWhisperCommandAsync(object? sender, CommandEventArgs e)
        {
            _ = await OnCommand(sender, e);
        }

        public abstract Task<CommandResult> OnCommand(object? sender, CommandEventArgs e);
        public abstract Task Register();

        public async Task<DefaultCommand> RegisterDefaultCommand(DefaultCommand defaultCommand)
        {
            var registeredDefaultCommand = await CommandHandler.GetDefaultCommandFromDb(defaultCommand.CommandName);
            if (registeredDefaultCommand != null)
            {
                return registeredDefaultCommand;
            }
            else
            {
                return await CommandHandler.AddDefaultCommand(defaultCommand);
            }
        }

        protected async Task RegisterDefaultCommand(
            string command,
            IBaseCommandService baseCommandService,
            string moduleName,
            Rank minimumRank = Rank.Viewer,
            bool sayCooldown = true,
            bool sayRankRequirement = false,
            int userCooldown = 0,
            int globalCoolDown = 0,
            string description = "")
        {
            var defaultCommand = new DefaultCommand
            {
                CommandName = command,
                CustomCommandName = command,
                ModuleName = moduleName,
                MinimumRank = minimumRank,
                SayCooldown = sayCooldown,
                SayRankRequirement = sayRankRequirement,
                UserCooldown = userCooldown,
                GlobalCooldown = globalCoolDown,
                Description = description
            };

            defaultCommand = await RegisterDefaultCommand(defaultCommand);
            CommandHandler.AddCommand(defaultCommand, baseCommandService);
        }

        protected async Task UnregisterDefaultCommand(string command)
        {
            await CommandHandler.DeleteDefaultCommand(command);
        }
    }
}
