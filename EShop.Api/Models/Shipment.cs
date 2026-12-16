using EShop.Api.Enum;

namespace EShop.Api.Models;

public class Shipment
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public int? TradeOfferId { get; set; }
    public string SenderId { get; set; } = string.Empty;
    public string ReceiverId { get; set; } = string.Empty;

    public DeliveryMethod Method { get; set; }
    public string RecipientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    public string? TrackingCode { get; set; }

    public ShipmentStatus Status { get; set; } = ShipmentStatus.Created;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ShippedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
}
