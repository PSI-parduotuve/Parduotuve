using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EShop.Api.Data;
using EShop.Api.DTO.Shipments;
using EShop.Api.Enum;
using EShop.Api.IntegrationTests.Infrastructure;
using EShop.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EShop.Api.IntegrationTests.Shipments;

public class ShipmentApiTests(WebApplicationFactory<Program> factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task ShipmentForAcceptedTrade_CanBeCreatedShippedAndReceived()
    {
        const string receiverId = "shipment-receiver-999";
        const string receiverEmail = "shipment-receiver@example.com";
        var offeredItemId = await AuthClient.CreateTestItemAsync(name: "Mainams siūlomas daiktas");
        var requestedItemId = await Factory.Services.CreateTestItemForOwnerAsync(
            receiverId,
            "Mainams prašomas daiktas");

        int tradeOfferId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new IdentityUser
            {
                Id = receiverId,
                UserName = receiverEmail,
                NormalizedUserName = receiverEmail.ToUpperInvariant(),
                Email = receiverEmail,
                NormalizedEmail = receiverEmail.ToUpperInvariant()
            });
            var tradeOffer = new TradeOffer
            {
                ConversationId = 1,
                ProposerId = TestAuthHandler.DefaultUserId,
                ReceiverId = receiverId,
                OfferedItemId = offeredItemId,
                RequestedItemId = requestedItemId,
                Status = TradeOfferStatus.Accepted
            };
            db.TradeOffers.Add(tradeOffer);
            await db.SaveChangesAsync();
            tradeOfferId = tradeOffer.Id;
        }

        var createResponse = await AuthClient.PostAsJsonAsync(
            "/api/shipments",
            new CreateShipmentRequest(
                offeredItemId,
                receiverId,
                null,
                DeliveryMethod.ParcelLocker,
                "Jonas",
                "+37060000000",
                "Vilnius",
                tradeOfferId));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await createResponse.Content.ReadAsStreamAsync());
        var shipmentId = createdDoc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("Created", createdDoc.RootElement.GetProperty("status").GetString());

        var shipResponse = await AuthClient.PostAsJsonAsync(
            $"/api/shipments/{shipmentId}/ship",
            new MarkShippedRequest("TRACK-123"));

        Assert.Equal(HttpStatusCode.OK, shipResponse.StatusCode);
        using var shippedDoc = await JsonDocument.ParseAsync(await shipResponse.Content.ReadAsStreamAsync());
        Assert.Equal("Shipped", shippedDoc.RootElement.GetProperty("status").GetString());
        Assert.Equal("TRACK-123", shippedDoc.RootElement.GetProperty("trackingCode").GetString());

        var arrivalResponse = await AuthClient.PostAsync(
            $"/api/shipments/{shipmentId}/simulate-arrival",
            null);
        Assert.Equal(HttpStatusCode.OK, arrivalResponse.StatusCode);

        using var confirmRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/shipments/{shipmentId}/confirm-received");
        confirmRequest.Headers.Add(TestAuthHandler.UserIdHeader, receiverId);
        var confirmResponse = await AuthClient.SendAsync(confirmRequest);

        Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);
        using var deliveredDoc = await JsonDocument.ParseAsync(await confirmResponse.Content.ReadAsStreamAsync());
        Assert.Equal("Delivered", deliveredDoc.RootElement.GetProperty("status").GetString());
        Assert.NotNull(deliveredDoc.RootElement.GetProperty("deliveredAt").GetString());
    }
}
