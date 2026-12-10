namespace PenguinTwitchBot.Bot.Commands.Moderation
{
    public interface IDatabaseBackupAdmin
    {
        Task<bool> BackupDatabase();
        Task RestoreDatabase(string fileName);
    }
}
