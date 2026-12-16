namespace EShop.Api.DTO.Trades;

public sealed record CreateTradeOfferRequest(
    int RequestedItemId,
    int OfferedItemId,
    string? Note,
    int? ConversationId = null);
