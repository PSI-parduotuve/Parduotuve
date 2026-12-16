using EShop.Api.Models;
using EShop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using EShop.Api.Factories;
using EShop.Api.DTO;
using EShop.Api.Constants;

namespace EShop.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ItemsController : ControllerBase
{
    private readonly IItemService _itemService;
    private readonly IItemFileLoader _itemFileLoader;

    public ItemsController(IItemService itemService, IItemFileLoader itemFileLoader)
    {
        _itemService = itemService;
        _itemFileLoader = itemFileLoader;
    }

    [HttpGet]
    public async Task<ActionResult<List<Item>>> GetItems(
        [FromQuery] ItemFilter filter)
    {
        try
        {
            var items = await _itemService.GetFilteredAsync(filter);
            return Ok(items);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    [Authorize]
    [HttpGet("mine")]
    public async Task<ActionResult<List<Item>>> GetMyItems()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var items = await _itemService.GetByOwnerAsync(userId!);
        return Ok(items);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Item>> GetItem(int id)
    {
        var item = await _itemService.GetByIdAsync(id);

        if (item is null)
        {
            return NotFound();
        }

        return Ok(item);
    }

    [Authorize]
    [HttpPost]
    public async Task<ActionResult<Item>> CreateItem(CreateItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Prekės pavadinimas yra privalomas.");
        }

        Item item;

        try
        {
            item = ItemFactory.Create(request);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        item.OwnerId = userId;

        var createdItem = await _itemService.AddAsync(item);

        return CreatedAtAction(
            nameof(GetItem),
            new { id = createdItem.Id },
            createdItem);
    }

    [Authorize]
    [HttpPatch("{id}")]
    public async Task<IActionResult> UpdateItem(
        int id,
        UpdateItemRequest request)
    {
        if (request.Name is not null && string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Prekės pavadinimas yra privalomas.");

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var isStaff = User.IsInRole(RoleConstants.Admin) ||
              User.IsInRole(RoleConstants.Moderator);

        try
        {
            var updated = isStaff
                ? await _itemService.UpdateAsStaffAsync(id, request)
                : await _itemService.UpdateAsync(id, request, userId);

            if (!updated)
                return NotFound("Prekė nerasta arba neturite teisės jos redaguoti.");

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [Authorize]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteItem(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var isStaff = User.IsInRole(RoleConstants.Moderator) ||
              User.IsInRole(RoleConstants.Admin);

        try
        {
            var deleted = isStaff
                ? await _itemService.DeleteAsStaffAsync(id)
                : await _itemService.DeleteAsync(id, userId);

            if (!deleted)
                return NotFound();

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpPost("upload")]
    public async Task<IActionResult> UploadItems(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest("File is empty.");
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        await using var stream = file.OpenReadStream();

        var items = await _itemFileLoader.LoadAsync(stream);

        foreach (var item in items)
        {
            item.OwnerId = userId;
        }

        var savedItems = await _itemService.AddRangeAsync(items);

        return Ok(savedItems);
    }
}