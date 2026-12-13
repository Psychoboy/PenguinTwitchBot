using PenguinTwitchBot.Services;
using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PenguinTwitchBot.Bot.Commands.Fishing;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/fishing")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class FishingPlayersAdminController(
    IFishingService fishingService,
    IFishingShopService shopService,
    IFishingInventoryService inventoryService,
    IDisplayNameResolver? displayNameResolver = null) : ControllerBase
{
    [HttpPost("players/gold")]
    [ProducesResponseType(typeof(FishingPlayerGoldDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FishingPlayerGoldDto>> ManagePlayerGold([FromBody] ManagePlayerGoldRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Action))
        {
            return Problem(title: "Invalid gold request", detail: "UserId and action are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var userId = request.UserId.Trim();
        var username = string.IsNullOrWhiteSpace(request.Username) ? userId : request.Username.Trim();
        switch (request.Action.Trim().ToLowerInvariant())
        {
            case "add":
                if (request.Amount <= 0)
                    return Problem(title: "Invalid amount", detail: "Amount to add must be greater than 0.", statusCode: StatusCodes.Status400BadRequest);
                if (!await fishingService.AddGoldToUser(userId, username, request.Amount))
                    return Problem(title: "Balance limit exceeded", detail: $"Adding this amount would exceed the maximum gold balance of {int.MaxValue:N0}g.", statusCode: StatusCodes.Status400BadRequest);
                break;
            case "remove":
                if (request.Amount <= 0)
                    return Problem(title: "Invalid amount", detail: "Amount to remove must be greater than 0.", statusCode: StatusCodes.Status400BadRequest);
                if (!await fishingService.RemoveGoldFromUser(userId, request.Amount))
                    return Problem(title: "Insufficient gold", detail: "The player does not have enough gold to remove that amount.", statusCode: StatusCodes.Status409Conflict);
                break;
            case "set":
                if (request.Amount < 0)
                    return Problem(title: "Invalid amount", detail: "Gold balance cannot be negative.", statusCode: StatusCodes.Status400BadRequest);
                await fishingService.SetUserGold(userId, username, request.Amount);
                break;
            default:
                return Problem(title: "Invalid action", detail: $"Unknown gold action '{request.Action}'.", statusCode: StatusCodes.Status400BadRequest);
        }

        var updated = await fishingService.GetUserGold(userId);
        var storedName = updated?.Username ?? username;
        var shownName = displayNameResolver == null ? storedName : await displayNameResolver.ForUserIdAsync(userId, storedName);
        var login = displayNameResolver == null ? storedName : (await displayNameResolver.LoginsByUserIdsAsync([userId])).Get(userId, storedName);
        return Ok(new FishingPlayerGoldDto(userId, login, updated?.TotalGold ?? 0, shownName));
    }

    [HttpPost("players/give-item")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GivePlayerItem([FromBody] GivePlayerItemRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.UserId) || request.ShopItemId == Guid.Empty)
        {
            return Problem(title: "Invalid give-item request", detail: "UserId and ShopItemId are required.", statusCode: StatusCodes.Status400BadRequest);
        }

        var item = await shopService.GetShopItemById(request.ShopItemId);
        if (item == null)
        {
            return Problem(title: "Not found", detail: "Shop item not found.", statusCode: StatusCodes.Status404NotFound);
        }

        await inventoryService.GiveItemToUser(request.UserId.Trim(), request.ShopItemId);
        return NoContent();
    }
}
