using System.Security.Claims;
using EShop.Api.DTO;
using EShop.Api.Services;
using EShop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EShop.Api.Enum;

namespace EShop.Api.Controllers;

[ApiController]
[Route("api/reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [Authorize]
    [HttpPost("/api/items/{itemId:int}/reports")]
    public async Task<IActionResult> ReportItem(int itemId, CreateReportRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest("Pranešimo priežastis yra privaloma.");
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        try
        {
            await _reportService.ReportItemAsync(itemId, userId, request.Reason);
            return Ok();
        }
        catch (ModerationException exception)
        {
            return Conflict(exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(exception.Message);
        }
    }

    [Authorize]
    [HttpPost("/api/comments/{commentId:int}/reports")]
    public async Task<IActionResult> ReportComment(int commentId, CreateReportRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest("Pranešimo priežastis yra privaloma.");
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        try
        {
            await _reportService.ReportCommentAsync(commentId, userId, request.Reason);
            return Ok();
        }
        catch (ModerationException exception)
        {
            return Conflict(exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(exception.Message);
        }
    }

    [Authorize(Roles = $"{nameof(UserRole.Moderator)},{nameof(UserRole.Admin)}")]
    [HttpGet]
    public async Task<ActionResult<List<ReportedItemResponse>>> GetReportedItems()
    {
        return Ok(await _reportService.GetReportedItemsAsync());
    }

    [Authorize(Roles = $"{nameof(UserRole.Moderator)},{nameof(UserRole.Admin)}")]
    [HttpGet("comments")]
    public async Task<ActionResult<List<ReportedCommentResponse>>> GetReportedComments()
    {
        return Ok(await _reportService.GetReportedCommentsAsync());
    }

    [Authorize(Roles = $"{nameof(UserRole.Moderator)},{nameof(UserRole.Admin)}")]
    [HttpPost("{reportId:int}/dismiss")]
    public async Task<IActionResult> DismissReport(int reportId)
    {
        return await _reportService.DismissAsync(reportId)
            ? NoContent()
            : NotFound("Pranešimas nerastas arba jau išspręstas.");
    }
}