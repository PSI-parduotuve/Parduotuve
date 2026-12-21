using EShop.Api.Data;
using EShop.Api.DTO.Trades;
using EShop.Api.Enum;
using EShop.Api.Hubs;
using EShop.Api.Models;
using EShop.Api.Models.Chat;
using EShop.Api.Models.Items;
using EShop.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using Moq;

namespace EShop.Api.UnitTests.Services;

public class TradeServiceTests
{
    private static async Task<(AppDbContext Context, TradeService Service)> CreateSeededServiceAsync()
    {
        var context = TestHelpers.CreateInMemoryContext();

        context.Users.AddRange(
            new IdentityUser { Id = "user-a", Email = "a@example.com", NormalizedEmail = "A@EXAMPLE.COM" },
            new IdentityUser { Id = "user-b", Email = "b@example.com", NormalizedEmail = "B@EXAMPLE.COM" },
            new IdentityUser { Id = "user-c", Email = "c@example.com", NormalizedEmail = "C@EXAMPLE.COM" });

        context.Items.AddRange(
            new Clothing { Id = 1, Name = "Paspirtukas", OwnerId = "user-a" },
            new Clothing { Id = 2, Name = "Kepurė", OwnerId = "user-b" },
            new Clothing { Id = 3, Name = "Kuprinė", OwnerId = "user-c" });

        await context.SaveChangesAsync();

        var clientsMock = new Mock<IHubClients>();
        var clientProxyMock = new Mock<IClientProxy>();
        clientsMock.Setup(c => c.Group(It.IsAny<string>())).Returns(clientProxyMock.Object);

        var hubMock = new Mock<IHubContext<ChatHub>>();
        hubMock.Setup(h => h.Clients).Returns(clientsMock.Object);

        return (context, new TradeService(context, hubMock.Object));
    }

    [Fact]
    public async Task ProposeAsync_ValidItems_CreatesConversationOfferAndMessage()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var offer = await service.ProposeAsync("user-a", new CreateTradeOfferRequest(
            RequestedItemId: 2,
            OfferedItemId: 1,
            Note: "Ar tinka mainai?"));

        Assert.Equal(TradeOfferStatus.Pending, offer.Status);
        Assert.Equal("Paspirtukas", offer.OfferedItemName);
        Assert.Equal("Kepurė", offer.RequestedItemName);
        Assert.Single(context.Conversations);
        Assert.Single(context.Messages);
    }

    [Fact]
    public async Task ProposeAsync_ExistingConversationForUsers_ReusesLatestAndRestoresIt()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;
        var deletedAt = DateTime.UtcNow;

        context.Conversations.AddRange(
            new Conversation
            {
                Id = 1,
                User1Id = "user-a",
                User2Id = "user-b",
                ItemId = 1
            },
            new Conversation
            {
                Id = 2,
                User1Id = "user-b",
                User2Id = "user-a",
                ItemId = 3,
                User1DeletedAt = deletedAt,
                User2DeletedAt = deletedAt
            });
        await context.SaveChangesAsync();

        var offer = await service.ProposeAsync(
            "user-a",
            new CreateTradeOfferRequest(2, 1, null, ConversationId: 999));

        var latestConversation = await context.Conversations.FindAsync(2);
        Assert.Equal(2, offer.ConversationId);
        Assert.Null(latestConversation!.User1DeletedAt);
        Assert.Null(latestConversation.User2DeletedAt);
        Assert.Equal(2, await context.Conversations.CountAsync());
    }

    [Fact]
    public async Task ProposeAsync_SamePendingOfferExists_ThrowsAndDoesNotCreateAnother()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        await service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 1, null));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 1, null)));

        Assert.Single(context.TradeOffers);
        Assert.Single(context.Messages);
    }

    [Fact]
    public async Task ProposeAsync_DifferentPendingOfferInConversation_RejectsPreviousAsCounteroffer()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var previous = await service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 1, null));

        var counteroffer = await service.ProposeAsync("user-b", new CreateTradeOfferRequest(1, 2, null));

        var rejectedOffer = await context.TradeOffers.FindAsync(previous.Id);
        Assert.Equal(TradeOfferStatus.Rejected, rejectedOffer!.Status);
        Assert.NotNull(rejectedOffer.RespondedAt);
        Assert.Equal(TradeOfferStatus.Pending, counteroffer.Status);
        Assert.Contains("kontrapasiūlymas", context.Messages.OrderByDescending(m => m.Id).First().Text);
    }

    [Fact]
    public async Task ProposeAsync_InvalidItemsOrOwnership_ThrowsExpectedException()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;
        context.Items.Add(new Clothing { Id = 4, Name = "Be savininko" });
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.ProposeAsync("user-a", new CreateTradeOfferRequest(999, 1, null)));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 999, null)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.ProposeAsync("user-b", new CreateTradeOfferRequest(2, 1, null)));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ProposeAsync("user-a", new CreateTradeOfferRequest(1, 1, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProposeAsync("user-a", new CreateTradeOfferRequest(4, 1, null)));
    }

    [Fact]
    public async Task ProposeAsync_ItemInAcceptedTradeOrActiveShipment_ThrowsInvalidOperation()
    {
        var (tradeContext, tradeService) = await CreateSeededServiceAsync();
        await using var _ = tradeContext;
        tradeContext.TradeOffers.Add(new TradeOffer
        {
            Id = 5,
            ConversationId = 1,
            ProposerId = "user-a",
            ReceiverId = "user-c",
            OfferedItemId = 1,
            RequestedItemId = 3,
            Status = TradeOfferStatus.Accepted
        });
        await tradeContext.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            tradeService.ProposeAsync("user-b", new CreateTradeOfferRequest(1, 2, null)));

        var (shipmentContext, shipmentService) = await CreateSeededServiceAsync();
        await using var __ = shipmentContext;
        shipmentContext.Shipments.Add(new Shipment
        {
            ItemId = 1,
            SenderId = "user-a",
            ReceiverId = "user-b",
            Status = ShipmentStatus.Created
        });
        await shipmentContext.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            shipmentService.ProposeAsync("user-b", new CreateTradeOfferRequest(1, 2, null)));
    }

    [Fact]
    public async Task GetByConversationAsync_ParticipantGetsNewestOffersAndStrangerIsRejected()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;
        var olderDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        context.Conversations.Add(new Conversation
        {
            Id = 10,
            User1Id = "user-a",
            User2Id = "user-b",
            ItemId = 2
        });
        context.TradeOffers.AddRange(
            new TradeOffer
            {
                Id = 1,
                ConversationId = 10,
                ProposerId = "user-a",
                ReceiverId = "user-b",
                OfferedItemId = 1,
                RequestedItemId = 2,
                CreatedAt = olderDate
            },
            new TradeOffer
            {
                Id = 2,
                ConversationId = 10,
                ProposerId = "user-b",
                ReceiverId = "user-a",
                OfferedItemId = 2,
                RequestedItemId = 1,
                CreatedAt = olderDate.AddDays(1)
            });
        await context.SaveChangesAsync();

        var offers = await service.GetByConversationAsync(10, "user-a");

        Assert.Equal(new[] { 2, 1 }, offers.Select(o => o.Id));
        Assert.Equal("Kepurė", offers[0].OfferedItemName);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetByConversationAsync(10, "user-c"));
    }

    [Fact]
    public async Task AcceptAsync_AcceptsOfferAndRejectsCompetingOffers()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var offer1 = await service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 1, null));
        var offer2 = await service.ProposeAsync("user-c", new CreateTradeOfferRequest(2, 3, null));

        var accepted = await service.AcceptAsync(offer1.Id, "user-b");

        Assert.Equal(TradeOfferStatus.Accepted, accepted.Status);
        Assert.Equal(TradeOfferStatus.Rejected, (await context.TradeOffers.FindAsync(offer2.Id))!.Status);
    }

    [Fact]
    public async Task AcceptAsync_OnlyReceiverCanAcceptPendingOffer()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;
        var offer = await service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 1, null));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.AcceptAsync(offer.Id, "user-a"));

        var accepted = await service.AcceptAsync(offer.Id, "user-b");

        Assert.Equal(TradeOfferStatus.Accepted, accepted.Status);
        Assert.NotNull(accepted.RespondedAt);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AcceptAsync(offer.Id, "user-b"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.AcceptAsync(999, "user-b"));
    }

    [Fact]
    public async Task RejectAsync_OnlyReceiverCanRejectPendingOffer()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;
        var offer = await service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 1, null));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RejectAsync(offer.Id, "user-a"));

        var rejected = await service.RejectAsync(offer.Id, "user-b");

        Assert.Equal(TradeOfferStatus.Rejected, rejected.Status);
        Assert.NotNull(rejected.RespondedAt);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RejectAsync(offer.Id, "user-b"));
    }

    [Fact]
    public async Task CancelAsync_BeforeShipment_CancelsOfferAndUnlocksItems()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var offer = await service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 1, null));
        await service.AcceptAsync(offer.Id, "user-b");

        var cancelled = await service.CancelAsync(offer.Id, "user-a");

        Assert.Equal(TradeOfferStatus.Cancelled, cancelled.Status);

        var nextOffer = await service.ProposeAsync("user-c", new CreateTradeOfferRequest(2, 3, null));
        Assert.Equal(TradeOfferStatus.Pending, nextOffer.Status);
    }

    [Fact]
    public async Task CancelAsync_CancelsCreatedShipmentButRejectsAlreadyShippedTrade()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;
        var offer = await service.ProposeAsync("user-a", new CreateTradeOfferRequest(2, 1, null));
        await service.AcceptAsync(offer.Id, "user-b");

        var shipment = new Shipment
        {
            ItemId = 1,
            TradeOfferId = offer.Id,
            SenderId = "user-a",
            ReceiverId = "user-b",
            Status = ShipmentStatus.Created
        };
        context.Shipments.Add(shipment);
        await context.SaveChangesAsync();

        await service.CancelAsync(offer.Id, "user-b");

        Assert.Equal(ShipmentStatus.Cancelled, shipment.Status);
        Assert.Equal(TradeOfferStatus.Cancelled, (await context.TradeOffers.FindAsync(offer.Id))!.Status);

        var activeOffer = await service.ProposeAsync("user-c", new CreateTradeOfferRequest(2, 3, null));
        await service.AcceptAsync(activeOffer.Id, "user-b");
        context.Shipments.Add(new Shipment
        {
            ItemId = 3,
            TradeOfferId = activeOffer.Id,
            SenderId = "user-c",
            ReceiverId = "user-b",
            Status = ShipmentStatus.Shipped
        });
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CancelAsync(activeOffer.Id, "user-c"));
        Assert.Equal(TradeOfferStatus.Accepted, (await context.TradeOffers.FindAsync(activeOffer.Id))!.Status);
    }
}
