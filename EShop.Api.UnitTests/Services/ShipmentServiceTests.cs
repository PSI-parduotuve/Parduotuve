using EShop.Api.Data;
using EShop.Api.DTO.Shipments;
using EShop.Api.Enum;
using EShop.Api.Models;
using EShop.Api.Models.Items;
using EShop.Api.Services;
using Microsoft.AspNetCore.Identity;

namespace EShop.Api.UnitTests.Services;

public class ShipmentServiceTests
{
    private static async Task<(AppDbContext Context, ShipmentService Service)> CreateSeededServiceAsync()
    {
        var context = TestHelpers.CreateInMemoryContext();

        context.Users.AddRange(
            new IdentityUser
            {
                Id = "sender-1",
                Email = "sender@example.com",
                NormalizedEmail = "SENDER@EXAMPLE.COM"
            },
            new IdentityUser
            {
                Id = "receiver-1",
                Email = "receiver@example.com",
                NormalizedEmail = "RECEIVER@EXAMPLE.COM"
            });
        context.Items.AddRange(
            new Clothing { Id = 1, Name = "Batai", OwnerId = "sender-1" },
            new Clothing { Id = 10, Name = "Kepurė", OwnerId = "receiver-1" });
        context.TradeOffers.Add(new TradeOffer
        {
            Id = 1,
            ConversationId = 1,
            ProposerId = "sender-1",
            ReceiverId = "receiver-1",
            OfferedItemId = 1,
            RequestedItemId = 10,
            Status = TradeOfferStatus.Accepted
        });
        await context.SaveChangesAsync();

        return (context, new ShipmentService(context));
    }

    private static CreateShipmentRequest ValidRequest(int itemId = 1, string receiverId = "receiver-1") =>
        new(itemId, receiverId, null, DeliveryMethod.ParcelLocker, "Petras", "+37061111111", "Kaunas");

    private static CreateShipmentRequest EmailRequest(string? email) =>
        new(1, null, email, DeliveryMethod.ParcelLocker, "Petras", "+37061111111", "Kaunas");

    private static async Task<ShipmentResponse> CreateShippedAsync(ShipmentService service)
    {
        var created = await service.CreateAsync("sender-1", ValidRequest());
        return await service.MarkAsShippedAsync(created.Id, "sender-1", null);
    }

    private static async Task<ShipmentResponse> CreateArrivedAsync(ShipmentService service)
    {
        var shipped = await CreateShippedAsync(service);
        return await service.SimulateArrivalAsync(shipped.Id, "sender-1");
    }

    [Fact]
    public async Task CreateAsync_ValidData_CreatesShipment()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var result = await service.CreateAsync("sender-1", ValidRequest());

        Assert.Equal(ShipmentStatus.Created, result.Status);
        Assert.Equal("Batai", result.ItemName);
        Assert.Equal("receiver-1", result.ReceiverId);
    }

    [Fact]
    public async Task CreateAsync_WithoutAcceptedTradeOffer_ThrowsInvalidOperation()
    {
        var context = TestHelpers.CreateInMemoryContext();
        await using var _ = context;

        context.Users.AddRange(
            new IdentityUser { Id = "u1", Email = "u1@example.com", NormalizedEmail = "U1@EXAMPLE.COM" },
            new IdentityUser { Id = "u2", Email = "u2@example.com", NormalizedEmail = "U2@EXAMPLE.COM" });
        context.Items.Add(new Clothing { Id = 50, Name = "Paltas", OwnerId = "u1" });
        await context.SaveChangesAsync();

        var service = new ShipmentService(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync("u1", ValidRequest(itemId: 50, receiverId: "u2")));
    }

    [Theory]
    [InlineData("", "+37061111111", "Kaunas", "receiver-1")]
    [InlineData("Petras", "+37061111111", "Kaunas", "sender-1")]
    public async Task CreateAsync_InvalidInput_ThrowsArgumentException(string name, string phone, string dest, string receiverId)
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync("sender-1",
                new CreateShipmentRequest(1, receiverId, null, DeliveryMethod.Courier, name, phone, dest)));
    }

    [Fact]
    public async Task CreateAsync_BusinessRuleViolations_ThrowsExpectedExceptions()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.CreateAsync("sender-1", ValidRequest(itemId: 999)));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.CreateAsync("sender-1", ValidRequest(receiverId: "unknown")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateAsync("hacker", ValidRequest()));

        await service.CreateAsync("sender-1", ValidRequest());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync("sender-1", ValidRequest()));
    }

    [Fact]
    public async Task CreateAsync_ReceiverByEmail_IsCaseInsensitiveAndStoresReceiverId()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var result = await service.CreateAsync("sender-1", EmailRequest("  Receiver@EXAMPLE.com "));

        Assert.Equal("receiver-1", result.ReceiverId);
    }

    [Fact]
    public async Task CreateAsync_UnknownEmail_ThrowsKeyNotFound()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.CreateAsync("sender-1", EmailRequest("nobody@nowhere.com")));
    }

    [Fact]
    public async Task CreateAsync_OwnEmail_ThrowsArgumentException()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync("sender-1", EmailRequest("sender@example.com")));
    }

    [Fact]
    public async Task CreateAsync_NoReceiverGiven_ThrowsArgumentException()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync("sender-1", EmailRequest(null)));
    }

    [Fact]
    public async Task GetMyShipmentsAndGetById_FiltersByParticipant()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var created = await service.CreateAsync("sender-1", ValidRequest());

        Assert.Single(await service.GetMyShipmentsAsync("sender-1"));
        Assert.Single(await service.GetMyShipmentsAsync("receiver-1"));
        Assert.Empty(await service.GetMyShipmentsAsync("stranger"));

        Assert.NotNull(await service.GetByIdAsync(created.Id, "receiver-1"));
        Assert.Null(await service.GetByIdAsync(created.Id, "stranger"));
    }

    [Fact]
    public async Task MarkAsShippedAsync_GeneratesOrPreservesTrackingCode()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var s1 = await service.CreateAsync("sender-1", ValidRequest());
        var shipped1 = await service.MarkAsShippedAsync(s1.Id, "sender-1", null);
        Assert.Equal(ShipmentStatus.Shipped, shipped1.Status);
        Assert.StartsWith("LT", shipped1.TrackingCode);

        context.Items.AddRange(
            new Clothing { Id = 2, Name = "Striukė", OwnerId = "sender-1" },
            new Clothing { Id = 11, Name = "Šalikas", OwnerId = "receiver-1" });
        context.TradeOffers.Add(new TradeOffer
        {
            Id = 2,
            ConversationId = 2,
            ProposerId = "sender-1",
            ReceiverId = "receiver-1",
            OfferedItemId = 2,
            RequestedItemId = 11,
            Status = TradeOfferStatus.Accepted
        });
        await context.SaveChangesAsync();
        var s2 = await service.CreateAsync("sender-1", ValidRequest(itemId: 2));
        var shipped2 = await service.MarkAsShippedAsync(s2.Id, "sender-1", "DPD-123");
        Assert.Equal("DPD-123", shipped2.TrackingCode);
    }

    [Fact]
    public async Task CancelAsync_CreatedCancelsPairedTradeAndAllowsNewOffer_ShippedThrows()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var s1 = await service.CreateAsync("sender-1", ValidRequest());
        await service.CancelAsync(s1.Id, "sender-1");
        Assert.Equal(ShipmentStatus.Cancelled, (await service.GetByIdAsync(s1.Id, "sender-1"))!.Status);
        Assert.Equal(TradeOfferStatus.Cancelled, (await context.TradeOffers.FindAsync(1))!.Status);

        context.TradeOffers.Add(new TradeOffer
        {
            Id = 3,
            ConversationId = 1,
            ProposerId = "sender-1",
            ReceiverId = "receiver-1",
            OfferedItemId = 1,
            RequestedItemId = 10,
            Status = TradeOfferStatus.Accepted
        });
        await context.SaveChangesAsync();

        var s2 = await service.CreateAsync("sender-1", ValidRequest());
        await service.MarkAsShippedAsync(s2.Id, "sender-1", "LT999");

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelAsync(s2.Id, "sender-1"));
    }

    [Fact]
    public async Task SimulateArrivalAsync_ShippedShipment_BecomesArrived()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var shipped = await CreateShippedAsync(service);
        var result = await service.SimulateArrivalAsync(shipped.Id, "receiver-1");

        Assert.Equal(ShipmentStatus.Arrived, result.Status);
        Assert.Null(result.DeliveredAt);
    }

    [Fact]
    public async Task SimulateArrivalAsync_NotShipped_ThrowsInvalidOperation()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var created = await service.CreateAsync("sender-1", ValidRequest());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SimulateArrivalAsync(created.Id, "sender-1"));
    }

    [Fact]
    public async Task SimulateArrivalAsync_StrangerOrUnknownId_ThrowsKeyNotFound()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var shipped = await CreateShippedAsync(service);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.SimulateArrivalAsync(shipped.Id, "stranger"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.SimulateArrivalAsync(999, "sender-1"));
    }

    [Fact]
    public async Task ConfirmReceivedAsync_ReceiverOnArrivedShipment_BecomesDelivered()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var arrived = await CreateArrivedAsync(service);
        var result = await service.ConfirmReceivedAsync(arrived.Id, "receiver-1");

        Assert.Equal(ShipmentStatus.Delivered, result.Status);
        Assert.NotNull(result.DeliveredAt);
    }

    [Fact]
    public async Task ConfirmReceivedAsync_BothShipmentsDelivered_CompletesTradeOffer()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var s1 = await service.CreateAsync("sender-1", ValidRequest(itemId: 1, receiverId: "receiver-1"));
        await service.MarkAsShippedAsync(s1.Id, "sender-1", null);
        await service.SimulateArrivalAsync(s1.Id, "receiver-1");
        await service.ConfirmReceivedAsync(s1.Id, "receiver-1");

        Assert.Equal(TradeOfferStatus.Accepted, (await context.TradeOffers.FindAsync(1))!.Status);

        var s2 = await service.CreateAsync("receiver-1", ValidRequest(itemId: 10, receiverId: "sender-1"));
        await service.MarkAsShippedAsync(s2.Id, "receiver-1", null);
        await service.SimulateArrivalAsync(s2.Id, "sender-1");
        await service.ConfirmReceivedAsync(s2.Id, "sender-1");

        Assert.Equal(TradeOfferStatus.Completed, (await context.TradeOffers.FindAsync(1))!.Status);
    }

    [Fact]
    public async Task ConfirmReceivedAsync_Sender_ThrowsUnauthorizedAccess()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var arrived = await CreateArrivedAsync(service);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.ConfirmReceivedAsync(arrived.Id, "sender-1"));
    }

    [Fact]
    public async Task ConfirmReceivedAsync_StrangerOrUnknownId_ThrowsKeyNotFound()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var arrived = await CreateArrivedAsync(service);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.ConfirmReceivedAsync(arrived.Id, "stranger"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.ConfirmReceivedAsync(999, "receiver-1"));
    }

    [Fact]
    public async Task ConfirmReceivedAsync_NotArrivedYet_ThrowsInvalidOperation()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var shipped = await CreateShippedAsync(service);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ConfirmReceivedAsync(shipped.Id, "receiver-1"));
    }

    [Fact]
    public async Task ConfirmReceivedAsync_CalledTwice_SecondCallThrowsInvalidOperation()
    {
        var (context, service) = await CreateSeededServiceAsync();
        await using var _ = context;

        var arrived = await CreateArrivedAsync(service);
        await service.ConfirmReceivedAsync(arrived.Id, "receiver-1");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ConfirmReceivedAsync(arrived.Id, "receiver-1"));
    }
}
