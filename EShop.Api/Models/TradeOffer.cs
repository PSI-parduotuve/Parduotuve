using EShop.Api.Enum;

namespace EShop.Api.Models;

public class TradeOffer
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public string ProposerId { get; set; } = string.Empty;
    public string ReceiverId { get; set; } = string.Empty;
    public int OfferedItemId { get; set; }
    public int RequestedItemId { get; set; }
    public TradeOfferStatus Status { get; set; } = TradeOfferStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }
}
