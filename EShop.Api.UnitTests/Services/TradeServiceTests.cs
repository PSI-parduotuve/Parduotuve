using EShop.Api.Data;
using EShop.Api.DTO.Trades;
using EShop.Api.Enum;
using EShop.Api.Hubs;
using EShop.Api.Models.Items;
using EShop.Api.Services;
using Microsoft.AspNetCore.Identity;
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
}
