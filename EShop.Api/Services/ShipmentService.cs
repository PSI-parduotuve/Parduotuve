using EShop.Api.Data;
using EShop.Api.DTO.Shipments;
using EShop.Api.Enum;
using EShop.Api.Models;
using EShop.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace EShop.Api.Services;

public sealed class ShipmentService : IShipmentService
{
    private readonly AppDbContext _context;

    public ShipmentService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ShipmentResponse> CreateAsync(
        string senderId,
        CreateShipmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.RecipientName) ||
            string.IsNullOrWhiteSpace(request.PhoneNumber) ||
            string.IsNullOrWhiteSpace(request.Destination))
        {
            throw new ArgumentException("Visi gavėjo ir pristatymo laukai yra privalomi.");
        }

        

        IdentityUser receiver;

    if (!string.IsNullOrWhiteSpace(request.ReceiverId))
    {
        receiver = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == request.ReceiverId)
            ?? throw new KeyNotFoundException("Gavėjas nerastas.");
    }
    else if (!string.IsNullOrWhiteSpace(request.ReceiverEmail))
    {
       var normalizedEmail = request.ReceiverEmail.Trim().ToUpperInvariant();

        receiver = await _context.Users
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail)
            ?? throw new KeyNotFoundException("Gavėjas nerastas.");
    }
    else
    {
        throw new ArgumentException("Nurodykite gavėją.");
    }

        if (receiver.Id == senderId)
        {
            throw new ArgumentException("Negalite siųsti siuntos pats sau.");
        }

        var item = await _context.Items
            .FirstOrDefaultAsync(i => i.Id == request.ItemId)
            ?? throw new KeyNotFoundException("Prekė nerasta.");

        if (item.OwnerId != senderId)
        {
            throw new UnauthorizedAccessException("Siuntimą gali sukurti tik prekės savininkas.");
        }

        var activeExists = await _context.Shipments
            .AnyAsync(s => s.ItemId == request.ItemId && s.Status != ShipmentStatus.Cancelled);

        if (activeExists)
        {
            throw new InvalidOperationException("Šiai prekei jau yra sukurtas aktyvus siuntimas.");
        }

        var shipment = new Shipment
        {
            ItemId = request.ItemId,
            SenderId = senderId,
            ReceiverId = receiver.Id,
            Method = request.Method,
            RecipientName = request.RecipientName.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(),
            Destination = request.Destination.Trim(),
            Status = ShipmentStatus.Created,
            CreatedAt = DateTime.UtcNow
        };

        _context.Shipments.Add(shipment);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
                                           pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new InvalidOperationException("Šiai prekei jau yra sukurtas aktyvus siuntimas.", ex);
        }

        return MapToResponse(shipment, item.Name);
    }

    public async Task<List<ShipmentResponse>> GetMyShipmentsAsync(string userId)
    {
        return await (
            from shipment in _context.Shipments
            join item in _context.Items on shipment.ItemId equals item.Id into itemGroup
            from item in itemGroup.DefaultIfEmpty()
            where shipment.SenderId == userId || shipment.ReceiverId == userId
            orderby shipment.CreatedAt descending
            select new ShipmentResponse(
                shipment.Id,
                shipment.ItemId,
                item != null ? item.Name : null,
                shipment.SenderId,
                shipment.ReceiverId,
                shipment.Method,
                shipment.RecipientName,
                shipment.PhoneNumber,
                shipment.Destination,
                shipment.TrackingCode,
                shipment.Status,
                shipment.CreatedAt,
                shipment.ShippedAt,
                shipment.DeliveredAt)
        ).ToListAsync();
    }

    public async Task<ShipmentResponse?> GetByIdAsync(int id, string userId)
    {
        var shipment = await _context.Shipments
            .FirstOrDefaultAsync(s =>
                s.Id == id &&
                (s.SenderId == userId || s.ReceiverId == userId));

        if (shipment is null)
            return null;

        var itemName = await _context.Items
            .Where(i => i.Id == shipment.ItemId)
            .Select(i => i.Name)
            .FirstOrDefaultAsync();

        return MapToResponse(shipment, itemName);
    }

    public async Task<ShipmentResponse> MarkAsShippedAsync(
        int id,
        string senderId,
        string? trackingCode)
    {
        var shipment = await _context.Shipments
            .FirstOrDefaultAsync(s => s.Id == id && s.SenderId == senderId)
            ?? throw new KeyNotFoundException("Siunta nerasta.");

        if (shipment.Status != ShipmentStatus.Created)
        {
            throw new InvalidOperationException(
                "Išsiųsta galima pažymėti tik naujai sukurtą siuntą.");
        }

        shipment.Status = ShipmentStatus.Shipped;
        shipment.TrackingCode = string.IsNullOrWhiteSpace(trackingCode)
            ? $"LT{Random.Shared.Next(10000000, 99999999)}"
            : trackingCode.Trim();
        shipment.ShippedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var itemName = await _context.Items
            .Where(i => i.Id == shipment.ItemId)
            .Select(i => i.Name)
            .FirstOrDefaultAsync();

        return MapToResponse(shipment, itemName);
    }

    public async Task CancelAsync(int id, string senderId)
    {
        var shipment = await _context.Shipments
            .FirstOrDefaultAsync(s => s.Id == id && s.SenderId == senderId)
            ?? throw new KeyNotFoundException("Siunta nerasta.");

        if (shipment.Status != ShipmentStatus.Created)
        {
            throw new InvalidOperationException(
                "Atšaukti galima tik dar neišsiųstą siuntą.");
        }

        shipment.Status = ShipmentStatus.Cancelled;
        await _context.SaveChangesAsync();
    }

public async Task<ShipmentResponse> SimulateArrivalAsync(int id, string userId)
{
    var shipment = await _context.Shipments
        .FirstOrDefaultAsync(s =>
            s.Id == id &&
            (s.SenderId == userId || s.ReceiverId == userId))
        ?? throw new KeyNotFoundException("Siunta nerasta.");

    if (shipment.Status != ShipmentStatus.Shipped)
    {
        throw new InvalidOperationException(
            "Atvykimą galima simuliuoti tik išsiųstai siuntai.");
    }

    shipment.Status = ShipmentStatus.Arrived;
    await _context.SaveChangesAsync();

    return MapToResponse(shipment, await GetItemNameAsync(shipment.ItemId));
}

public async Task<ShipmentResponse> ConfirmReceivedAsync(int id, string currentUserId)
{
    var shipment = await _context.Shipments
        .FirstOrDefaultAsync(s =>
            s.Id == id &&
            (s.SenderId == currentUserId || s.ReceiverId == currentUserId))
        ?? throw new KeyNotFoundException("Siunta nerasta.");

    if (shipment.ReceiverId != currentUserId)
    {
        throw new UnauthorizedAccessException(
            "Tik gavėjas gali patvirtinti siuntos gavimą.");
    }

    if (shipment.Status != ShipmentStatus.Arrived)
    {
        throw new InvalidOperationException(
            "Siuntos gavimą galima patvirtinti tik jai atvykus.");
    }

    shipment.Status = ShipmentStatus.Delivered;
    shipment.DeliveredAt = DateTime.UtcNow;
    await _context.SaveChangesAsync();

    return MapToResponse(shipment, await GetItemNameAsync(shipment.ItemId));
}

private Task<string?> GetItemNameAsync(int itemId) =>
    _context.Items
        .Where(i => i.Id == itemId)
        .Select(i => i.Name)
        .FirstOrDefaultAsync();

    private static ShipmentResponse MapToResponse(Shipment s, string? itemName) =>
        new(
            s.Id,
            s.ItemId,
            itemName,
            s.SenderId,
            s.ReceiverId,
            s.Method,
            s.RecipientName,
            s.PhoneNumber,
            s.Destination,
            s.TrackingCode,
            s.Status,
            s.CreatedAt,
            s.ShippedAt,
            s.DeliveredAt);
}