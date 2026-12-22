using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EShop.Api.DTO.Trades;
using EShop.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EShop.Api.IntegrationTests.Trades;

public class TradeApiTests(WebApplicationFactory<Program> factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task ProposeAndAcceptTrade_UsesConversationAndReturnsOfferToParticipants()
    {
        const string receiverId = "other-user-999";
        var requestedItemId = await Factory.Services.CreateTestItemForOwnerAsync(
            receiverId,
            "Norimas daiktas");
        var offeredItemId = await AuthClient.CreateTestItemAsync(name: "Siūlomas daiktas");

        var conversationResponse = await AuthClient.PostAsync(
            $"/api/chat/conversations?itemId={requestedItemId}",
            null);
        Assert.Equal(HttpStatusCode.OK, conversationResponse.StatusCode);
        using var conversationDoc = await JsonDocument.ParseAsync(
            await conversationResponse.Content.ReadAsStreamAsync());
        var conversationId = conversationDoc.RootElement.GetProperty("id").GetInt32();

        var proposeResponse = await AuthClient.PostAsJsonAsync(
            "/api/trades",
            new CreateTradeOfferRequest(
                requestedItemId,
                offeredItemId,
                "Ar tinka?",
                conversationId));

        Assert.Equal(HttpStatusCode.OK, proposeResponse.StatusCode);
        using var offerDoc = await JsonDocument.ParseAsync(await proposeResponse.Content.ReadAsStreamAsync());
        var offerId = offerDoc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal(conversationId, offerDoc.RootElement.GetProperty("conversationId").GetInt32());
        Assert.Equal("Pending", offerDoc.RootElement.GetProperty("status").GetString());

        using var acceptRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/trades/{offerId}/accept");
        acceptRequest.Headers.Add(TestAuthHandler.UserIdHeader, receiverId);
        var acceptResponse = await AuthClient.SendAsync(acceptRequest);

        Assert.Equal(HttpStatusCode.OK, acceptResponse.StatusCode);
        using var acceptedDoc = await JsonDocument.ParseAsync(await acceptResponse.Content.ReadAsStreamAsync());
        Assert.Equal("Accepted", acceptedDoc.RootElement.GetProperty("status").GetString());

        using var receiverOffersRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/trades/conversation/{conversationId}");
        receiverOffersRequest.Headers.Add(TestAuthHandler.UserIdHeader, receiverId);
        var offersResponse = await AuthClient.SendAsync(receiverOffersRequest);

        Assert.Equal(HttpStatusCode.OK, offersResponse.StatusCode);
        using var offersDoc = await JsonDocument.ParseAsync(await offersResponse.Content.ReadAsStreamAsync());
        var offer = Assert.Single(offersDoc.RootElement.EnumerateArray());
        Assert.Equal(offerId, offer.GetProperty("id").GetInt32());
        Assert.Equal("Accepted", offer.GetProperty("status").GetString());
    }

    [Fact]
    public async Task ProposeTrade_OfferingAnotherUsersItem_ReturnsForbidden()
    {
        const string otherUserId = "other-user-999";
        var requestedItemId = await Factory.Services.CreateTestItemForOwnerAsync(
            otherUserId,
            "Requested");
        var offeredItemId = await Factory.Services.CreateTestItemForOwnerAsync(
            otherUserId,
            "Not mine");

        var response = await AuthClient.PostAsJsonAsync(
            "/api/trades",
            new CreateTradeOfferRequest(requestedItemId, offeredItemId, null));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
