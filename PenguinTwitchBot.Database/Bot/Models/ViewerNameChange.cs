namespace PenguinTwitchBot.Database.Bot.Models
{
    [IndexAttribute(nameof(UserId))]
    [IndexAttribute(nameof(OldUsername))]
    public class ViewerNameChange
    {
        [Key]
        public Guid Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string OldUsername { get; set; } = string.Empty;
        public string NewUsername { get; set; } = string.Empty;
        public string OldDisplayName { get; set; } = string.Empty;
        public string NewDisplayName { get; set; } = string.Empty;
        public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    }
}
