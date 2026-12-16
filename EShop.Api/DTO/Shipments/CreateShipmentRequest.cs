using EShop.Api.Enum;

namespace EShop.Api.DTO.Shipments;

public sealed record CreateShipmentRequest(
    int ItemId,
    string? ReceiverId,
    string? ReceiverEmail,
    DeliveryMethod Method,
    string RecipientName,
    string PhoneNumber,
    string Destination,
    int? TradeOfferId = null);
