namespace PenguinTwitchBot.Models.Api.V1;

public sealed record RaidRewardSettingsDto(
    bool Enabled,
    Guid? PointTypeId,
    long PointsToAward,
    int TimeWindowMinutes,
    string Message,
    string SubscriberMessage,
    string AnnouncementTemplate,
    string SubscriberExtendedTemplate,
    bool PostAnnouncement,
    bool PostReminders);

public sealed record RaidRewardsStateDto(RaidRewardSettingsDto Settings, IReadOnlyList<RafflePointTypeOptionDto> PointTypes);

public sealed record RaidRewardPreviewRequest(string? Text);

public sealed record PreviewSegmentDto(string Text, string? EmoteUrl);
