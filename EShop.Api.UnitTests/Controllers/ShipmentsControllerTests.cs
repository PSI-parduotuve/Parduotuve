using EShop.Api.Controllers;
using EShop.Api.DTO.Shipments;
using EShop.Api.Enum;
using EShop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EShop.Api.UnitTests.Controllers;

public class ShipmentsControllerTests
{
    private readonly Mock<IShipmentService> _mockService = new();
    private readonly ShipmentsController _controller;

    public ShipmentsControllerTests()
    {
        _controller = new ShipmentsController(_mockService.Object)
        {
            ControllerContext = TestHelpers.CreateControllerContext("user-1")
        };
    }

    private static ShipmentResponse SampleResponse(int id = 10, ShipmentStatus status = ShipmentStatus.Created) =>
        new(id, 1, "Striukė", "user-1", "user-2", DeliveryMethod.ParcelLocker, "Jonas", "+37060000000", "Vilnius", null, status, DateTime.UtcNow, null, null);

    private static CreateShipmentRequest SampleRequest() =>
        new(1, "user-2", null, DeliveryMethod.ParcelLocker, "Jonas", "+37060000000", "Vilnius");

    [Fact]
    public async Task CreateShipment_ValidRequest_ReturnsCreatedAtAction()
    {
        var request = SampleRequest();
        _mockService.Setup(s => s.CreateAsync("user-1", request)).ReturnsAsync(SampleResponse());

        var result = await _controller.CreateShipment(request);

        var created = Assert.IsType<CreatedAtActionResult>(result);
        Assert.Equal(10, ((ShipmentResponse)created.Value!).Id);
    }

    [Fact]
    public async Task CreateShipment_Unauthenticated_ReturnsUnauthorized()
    {
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await _controller.CreateShipment(SampleRequest());

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Theory]
    [InlineData(typeof(ArgumentException), typeof(BadRequestObjectResult))]
    [InlineData(typeof(UnauthorizedAccessException), typeof(ForbidResult))]
    [InlineData(typeof(KeyNotFoundException), typeof(NotFoundObjectResult))]
    [InlineData(typeof(InvalidOperationException), typeof(ConflictObjectResult))]
    public async Task CreateShipment_ServiceThrowsException_ReturnsExpectedStatus(Type exceptionType, Type expectedResultType)
    {
        var request = SampleRequest();
        var exception = (Exception)Activator.CreateInstance(exceptionType, "Klaida")!;
        _mockService.Setup(s => s.CreateAsync("user-1", request)).ThrowsAsync(exception);

        var result = await _controller.CreateShipment(request);

        Assert.IsType(expectedResultType, result);
    }

    [Fact]
    public async Task GetMyShipments_ReturnsOkWithList()
    {
        _mockService.Setup(s => s.GetMyShipmentsAsync("user-1"))
            .ReturnsAsync([SampleResponse(1), SampleResponse(2)]);

        var result = await _controller.GetMyShipments();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(2, Assert.IsType<List<ShipmentResponse>>(ok.Value).Count);
    }

    [Fact]
    public async Task GetShipment_FoundAndNotFound_ReturnsExpectedStatus()
    {
        _mockService.Setup(s => s.GetByIdAsync(10, "user-1")).ReturnsAsync(SampleResponse(10));
        _mockService.Setup(s => s.GetByIdAsync(99, "user-1")).ReturnsAsync((ShipmentResponse?)null);

        Assert.IsType<OkObjectResult>(await _controller.GetShipment(10));
        Assert.IsType<NotFoundObjectResult>(await _controller.GetShipment(99));
    }

    [Fact]
    public async Task MarkAsShipped_ValidAndErrors_ReturnsExpectedStatus()
    {
        _mockService.Setup(s => s.MarkAsShippedAsync(10, "user-1", "LT123"))
            .ReturnsAsync(SampleResponse(10, ShipmentStatus.Shipped));
        _mockService.Setup(s => s.MarkAsShippedAsync(99, "user-1", null))
            .ThrowsAsync(new KeyNotFoundException("Nerasta"));
        _mockService.Setup(s => s.MarkAsShippedAsync(11, "user-1", null))
            .ThrowsAsync(new InvalidOperationException("Netinkama būsena"));

        Assert.IsType<OkObjectResult>(await _controller.MarkAsShipped(10, new MarkShippedRequest("LT123")));
        Assert.IsType<NotFoundObjectResult>(await _controller.MarkAsShipped(99, null));
        Assert.IsType<BadRequestObjectResult>(await _controller.MarkAsShipped(11, null));
    }

    [Fact]
    public async Task CancelShipment_ValidAndInvalid_ReturnsExpectedStatus()
    {
        _mockService.Setup(s => s.CancelAsync(10, "user-1")).Returns(Task.CompletedTask);
        _mockService.Setup(s => s.CancelAsync(11, "user-1")).ThrowsAsync(new InvalidOperationException("Išsiųsta"));

        Assert.IsType<NoContentResult>(await _controller.CancelShipment(10));
        Assert.IsType<BadRequestObjectResult>(await _controller.CancelShipment(11));
    }

        [Fact]
    public async Task SimulateArrival_ValidAndErrors_ReturnsExpectedStatus()
    {
        _mockService.Setup(s => s.SimulateArrivalAsync(10, "user-1"))
            .ReturnsAsync(SampleResponse(10, ShipmentStatus.Arrived));
        _mockService.Setup(s => s.SimulateArrivalAsync(99, "user-1"))
            .ThrowsAsync(new KeyNotFoundException("Nerasta"));
        _mockService.Setup(s => s.SimulateArrivalAsync(11, "user-1"))
            .ThrowsAsync(new InvalidOperationException("Netinkama būsena"));

        Assert.IsType<OkObjectResult>(await _controller.SimulateArrival(10));
        Assert.IsType<NotFoundObjectResult>(await _controller.SimulateArrival(99));
        Assert.IsType<BadRequestObjectResult>(await _controller.SimulateArrival(11));
    }

    [Fact]
    public async Task SimulateArrival_Unauthenticated_ReturnsUnauthorized()
    {
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        Assert.IsType<UnauthorizedResult>(await _controller.SimulateArrival(10));
    }

    [Fact]
    public async Task ConfirmReceived_ValidAndErrors_ReturnsExpectedStatus()
    {
        _mockService.Setup(s => s.ConfirmReceivedAsync(10, "user-1"))
            .ReturnsAsync(SampleResponse(10, ShipmentStatus.Delivered));
        _mockService.Setup(s => s.ConfirmReceivedAsync(99, "user-1"))
            .ThrowsAsync(new KeyNotFoundException("Nerasta"));
        _mockService.Setup(s => s.ConfirmReceivedAsync(11, "user-1"))
            .ThrowsAsync(new InvalidOperationException("Dar neatvyko"));
        _mockService.Setup(s => s.ConfirmReceivedAsync(12, "user-1"))
            .ThrowsAsync(new UnauthorizedAccessException("Tik gavėjas"));

        Assert.IsType<OkObjectResult>(await _controller.ConfirmReceived(10));
        Assert.IsType<NotFoundObjectResult>(await _controller.ConfirmReceived(99));
        Assert.IsType<BadRequestObjectResult>(await _controller.ConfirmReceived(11));

        var forbidden = Assert.IsType<ObjectResult>(await _controller.ConfirmReceived(12));
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task ConfirmReceived_Unauthenticated_ReturnsUnauthorized()
    {
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        Assert.IsType<UnauthorizedResult>(await _controller.ConfirmReceived(10));
    }
}