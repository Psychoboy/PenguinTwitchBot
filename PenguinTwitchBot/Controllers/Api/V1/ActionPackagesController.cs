using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PenguinTwitchBot.Controllers.Api.V1;

[ApiController]
[Route("api/v1/admin/actions")]
[Produces("application/json")]
[Authorize(Roles = "Streamer, Editor")]
public sealed class ActionPackagesController(IActionPackageService packages) : ControllerBase
{
    [HttpPost("export-package")]
    [ProducesResponseType(typeof(ExportPackageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExportPackageResponse>> ExportPackage([FromBody] ExportPackageRequest? request)
    {
        if (request is null)
        {
            return Problem(title: "Invalid request", detail: "An export request is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        return ToActionResult(await packages.ExportAsync(request), "Export failed");
    }

    [HttpPost("import-preview")]
    [ProducesResponseType(typeof(ImportPreviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImportPreviewResponse>> PreviewImport([FromBody] ImportPreviewRequest? request) =>
        ToActionResult(await packages.PreviewAsync(request?.Json), "Invalid package");

    [HttpPost("import-execute")]
    [ProducesResponseType(typeof(ImportExecuteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ImportExecuteResponse>> ExecuteImport([FromBody] ImportExecuteRequest? request)
    {
        if (request is null)
        {
            return Problem(title: "Invalid request", detail: "An import request is required.", statusCode: StatusCodes.Status400BadRequest);
        }

        return ToActionResult(await packages.ExecuteImportAsync(request), "Import failed");
    }

    private ActionResult<T> ToActionResult<T>(Result<T> result, string failureTitle)
    {
        if (result.TryGetValue(out var value))
        {
            return Ok(value);
        }

        var conflict = result.Error?.Kind == ErrorKind.Conflict;
        return Problem(
            title: conflict ? "Import conflict" : failureTitle,
            detail: result.Error?.Message,
            statusCode: conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest);
    }
}
