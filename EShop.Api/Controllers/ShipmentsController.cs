using System.Security.Claims;
using EShop.Api.DTO.Shipments;
using EShop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EShop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class ShipmentsController : ControllerBase
{
    private readonly IShipmentService _shipmentService;

    public ShipmentsController(IShipmentService shipmentService)
    {
        _shipmentService = shipmentService;
    }

    private string? GetCurrentUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpPost]
    public async Task<IActionResult> CreateShipment([FromBody] CreateShipmentRequest request)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        try
        {
            var created = await _shipmentService.CreateAsync(userId, request);
            return CreatedAtAction(nameof(GetShipment), new { id = created.Id }, created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpGet("mine")]
    public async Task<ActionResult<List<ShipmentResponse>>> GetMyShipments()
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        return Ok(await _shipmentService.GetMyShipmentsAsync(userId));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetShipment(int id)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var shipment = await _shipmentService.GetByIdAsync(id, userId);
        return shipment is null ? NotFound("Siunta nerasta.") : Ok(shipment);
    }

    [HttpPost("{id:int}/ship")]
    public async Task<IActionResult> MarkAsShipped(
        int id,
        [FromBody] MarkShippedRequest? request)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        try
        {
            var updated = await _shipmentService.MarkAsShippedAsync(
                id,
                userId,
                request?.TrackingCode);

            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

// simulation of arrival

[HttpPost("{id:int}/simulate-arrival")]
public async Task<IActionResult> SimulateArrival(int id)
{
    var userId = GetCurrentUserId();
    if (string.IsNullOrEmpty(userId))
        return Unauthorized();

    try
    {
        return Ok(await _shipmentService.SimulateArrivalAsync(id, userId));
    }
    catch (KeyNotFoundException ex)
    {
        return NotFound(ex.Message);
    }
    catch (InvalidOperationException ex)
    {
        return BadRequest(ex.Message);
    }
}

[HttpPost("{id:int}/confirm-received")]
public async Task<IActionResult> ConfirmReceived(int id)
{
    var userId = GetCurrentUserId();
    if (string.IsNullOrEmpty(userId))
        return Unauthorized();

    try
    {
        return Ok(await _shipmentService.ConfirmReceivedAsync(id, userId));
    }
    catch (KeyNotFoundException ex)
    {
        return NotFound(ex.Message);
    }
    catch (UnauthorizedAccessException ex)
    {
        return StatusCode(StatusCodes.Status403Forbidden, ex.Message);
    }
    catch (InvalidOperationException ex)
    {
        return BadRequest(ex.Message);
    }
}

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> CancelShipment(int id)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        try
        {
            await _shipmentService.CancelAsync(id, userId);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}