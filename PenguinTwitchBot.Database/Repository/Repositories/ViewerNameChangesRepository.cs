using Microsoft.EntityFrameworkCore;
using PenguinTwitchBot.Database.Bot.Core;

namespace PenguinTwitchBot.Database.Repository.Repositories
{
    public class ViewerNameChangesRepository(ApplicationDbContext context) : GenericRepository<ViewerNameChange>(context), IViewerNameChangesRepository
    {
        public async Task<ViewerNameChange?> RecordIfChangedAsync(Viewer viewer)
        {
            var stored = await _context.Viewers.AsNoTracking()
                .Where(x => x.UserId == viewer.UserId)
                .Select(x => new { x.Username, x.DisplayName })
                .FirstOrDefaultAsync();
            if (stored == null) return null;

            var newUsername = UsernameNormalizer.Normalize(viewer.Username);
            if (!IsChanged(stored.Username, newUsername) && !IsChanged(stored.DisplayName, viewer.DisplayName)) return null;

            var change = new ViewerNameChange
            {
                UserId = viewer.UserId,
                OldUsername = stored.Username,
                NewUsername = newUsername,
                OldDisplayName = stored.DisplayName,
                NewDisplayName = viewer.DisplayName,
                ChangedAt = DateTime.UtcNow
            };
            Add(change);
            return change;
        }

        private static bool IsChanged(string? oldName, string? newName) =>
            !string.IsNullOrWhiteSpace(oldName) && !string.IsNullOrWhiteSpace(newName) && oldName != newName;
    }
}
