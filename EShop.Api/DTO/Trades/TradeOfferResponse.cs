using EShop.Api.Enum;

namespace EShop.Api.DTO.Trades;

public sealed record TradeOfferResponse(
    int Id,
    int ConversationId,
    string ProposerId,
    string ReceiverId,
    int OfferedItemId,
    string? OfferedItemName,
    int RequestedItemId,
    string? RequestedItemName,
    TradeOfferStatus Status,
    DateTime CreatedAt,
    DateTime? RespondedAt);
