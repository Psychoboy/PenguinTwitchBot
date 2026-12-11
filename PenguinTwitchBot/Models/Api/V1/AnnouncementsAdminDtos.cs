namespace PenguinTwitchBot.Models.Api.V1;

public sealed record AnnouncementAdminDto(
    Guid Id,
    Guid Revision,
    string Message,
    string MessageHtml,
    string Severity,
    string? StartDate,
    string? EndDate,
    string Status);

public sealed record SaveAnnouncementRequest(
    string? Message,
    string? Severity,
    string? StartDate,
    string? EndDate,
    Guid? ExpectedRevision);
