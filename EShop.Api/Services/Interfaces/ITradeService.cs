using EShop.Api.DTO.Trades;

namespace EShop.Api.Services.Interfaces;

public interface ITradeService
{
    Task<TradeOfferResponse> ProposeAsync(string proposerId, CreateTradeOfferRequest request);
    Task<List<TradeOfferResponse>> GetByConversationAsync(int conversationId, string currentUserId);
    Task<TradeOfferResponse> AcceptAsync(int tradeOfferId, string currentUserId);
    Task<TradeOfferResponse> RejectAsync(int tradeOfferId, string currentUserId);
    Task<TradeOfferResponse> CancelAsync(int tradeOfferId, string currentUserId);
}
