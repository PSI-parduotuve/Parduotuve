using EShop.Api.Enum;

namespace EShop.Api.DTO.Shipments;

public sealed record CreateShipmentRequest(
    int ItemId,
    string ReceiverEmail,   // buvo: ReceiverId
    DeliveryMethod Method,
    string RecipientName,
    string PhoneNumber,
    string Destination);