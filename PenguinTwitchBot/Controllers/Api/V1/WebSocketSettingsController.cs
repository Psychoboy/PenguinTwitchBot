using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Notifications;

namespace PenguinTwitchBot.Controllers.Api.V1;

public sealed record WebSocketClientDto(
    Guid Id,
    string DisplayName,
    string State,
    int SentMessages,
    int DroppedMessages,
    int PeakPendingMessages,
    IReadOnlyList<string> Topics);

public sealed record WebSocketStatusDto(
    int GlobalQueueDepth,
    int GlobalQueueCapacity,
    int PerSocketQueueCapacity,
    int MaxGlobalQueueCapacity,
    int MaxPerSocketQueueCapacity,
    IReadOnlyList<WebSocketClientDto> Connections);

public sealed record SaveWebSocketSettingsRequest(int? GlobalQueueCapacity, int? PerSocketQueueCapacity);

[ApiController]
[Route("api/v1/admin/websockets")]
[Produces("application/json")]
[Authorize(Roles = "Streamer")]
public sealed class WebSocketSettingsController(IWebSocketMessenger messenger) : ControllerBase
{
    public const int MaxGlobalQueueCapacity = 100_000;
    public const int MaxPerSocketQueueCapacity = 10_000;
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [HttpGet]
    [ProducesResponseType(typeof(WebSocketStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WebSocketStatusDto>> GetStatus() => Ok(Map(await messenger.GetStatusAsync()));

    [HttpPut("settings")]
    [ProducesResponseType(typeof(WebSocketStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WebSocketStatusDto>> SaveSettings([FromBody] SaveWebSocketSettingsRequest? request)
    {
        if (request?.GlobalQueueCapacity is not { } global || request.PerSocketQueueCapacity is not { } perSocket)
        {
            return BadRequestProblem("Both queue capacities are required.");
        }
        if (global is < 1 or > MaxGlobalQueueCapacity)
        {
            return BadRequestProblem($"Global queue capacity must be between 1 and {MaxGlobalQueueCapacity:N0}.");
        }
        if (perSocket is < 1 or > MaxPerSocketQueueCapacity)
        {
            return BadRequestProblem($"Per-websocket queue capacity must be between 1 and {MaxPerSocketQueueCapacity:N0}.");
        }

        await WriteLock.WaitAsync();
        try
        {
            await messenger.ApplySettingsAsync(global, perSocket);
        }
        finally
        {
            WriteLock.Release();
        }
        return Ok(Map(await messenger.GetStatusAsync()));
    }

    [HttpPost("queue/clear")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult ClearGlobalQueue()
    {
        messenger.ClearGlobalQueue();
        return NoContent();
    }

    [HttpPost("connections/{id:guid}/reconnect")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reconnect(Guid id) =>
        await messenger.ReconnectSocketAsync(id)
            ? NoContent()
            : Problem(title: "Not found", detail: "That websocket client is no longer connected.", statusCode: StatusCodes.Status404NotFound);

    private static WebSocketStatusDto Map(WebSocketMessengerStatus status) => new(
        status.GlobalQueueDepth,
        status.GlobalQueueCapacity,
        status.PerSocketQueueCapacity,
        MaxGlobalQueueCapacity,
        MaxPerSocketQueueCapacity,
        status.Connections
            .Select(c => new WebSocketClientDto(c.Id, c.DisplayName, c.State.ToString(), c.SentMessages, c.DroppedMessages, c.PeakPendingMessages, c.Topics))
            .ToList());

    private ObjectResult BadRequestProblem(string detail) =>
        Problem(title: "Invalid request", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
