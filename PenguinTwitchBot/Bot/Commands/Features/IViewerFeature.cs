using PenguinTwitchBot.Bot.Events.Chat;

namespace PenguinTwitchBot.Bot.Commands.Features
{
    public interface IViewerFeature
    {
        List<string> GetActiveViewers();
        List<string> GetCurrentViewers();
        Task<string> GetDisplayNameByUsername(string username);
        Task<Follower?> GetFollowerAsync(string username);
        Task<Follower?> GetFollowerByUserIdAsync(string userId);
        Task<string> GetNameWithTitle(string username);
        Task<DateTime?> GetUserCreatedAsync(string username);
        Task<Viewer?> GetViewerById(Guid id);
        Task<Viewer?> GetViewerByUserName(string username);
        Task<Viewer?> GetViewerByUserId(string userId);
        Task<string?> GetViewerId(string username);
        Task<string?> GetCurrentUserId(string username);
        Task<bool> IsFollowerByUserId(string userId);
        Task<bool> IsModerator(string username);
        Task<bool> IsSubscriber(string username);
        Task OnChatMessage(ChatMessageEventArgs e);
        Task<CommandResult> OnCommand(object? sender, CommandEventArgs e);
        Task Register();
        Task SaveViewer(Viewer viewer);
        Task<List<Viewer>> SearchForViewer(string name);
        Task<IReadOnlyList<PreviousNameMatch>> SearchPreviousNames(string name);
        Task<IReadOnlyList<ViewerNameChange>> GetNameHistory(string userId);
        Task<List<Viewer>> GetViewersWithRoles();
        Task<IReadOnlyList<string>> UpdateRoles();
        Task<bool> UpdateEditors();
        Task<bool> UpdateModerators();
    }
}