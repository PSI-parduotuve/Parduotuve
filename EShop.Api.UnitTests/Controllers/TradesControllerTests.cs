using EShop.Api.Controllers;
using EShop.Api.DTO.Trades;
using EShop.Api.Enum;
using EShop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EShop.Api.UnitTests.Controllers;

public class TradesControllerTests
{
    private readonly Mock<ITradeService> _mockService = new();
    private readonly TradesController _controller;

    public TradesControllerTests()
    {
        _controller = new TradesController(_mockService.Object)
        {
            ControllerContext = TestHelpers.CreateControllerContext("user-1")
        };
    }

    private static CreateTradeOfferRequest SampleRequest() => new(2, 1, "Mainai?");

    private static TradeOfferResponse SampleResponse(int id = 10) =>
        new(id, 5, "user-1", "user-2", 1, "Batai", 2, "Kepurė",
            TradeOfferStatus.Pending, DateTime.UtcNow, null);

    [Fact]
    public async Task Propose_ValidRequest_ReturnsOk()
    {
        var request = SampleRequest();
        _mockService.Setup(s => s.ProposeAsync("user-1", request))
            .ReturnsAsync(SampleResponse());

        var result = await _controller.Propose(request);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(10, ((TradeOfferResponse)ok.Value!).Id);
    }

    [Fact]
    public async Task Propose_Unauthenticated_ReturnsUnauthorized()
    {
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await _controller.Propose(SampleRequest());

        Assert.IsType<UnauthorizedResult>(result);
        _mockService.Verify(s => s.ProposeAsync(It.IsAny<string>(), It.IsAny<CreateTradeOfferRequest>()), Times.Never);
    }

    [Theory]
    [InlineData(typeof(KeyNotFoundException), typeof(NotFoundObjectResult))]
    [InlineData(typeof(UnauthorizedAccessException), typeof(ObjectResult))]
    [InlineData(typeof(ArgumentException), typeof(BadRequestObjectResult))]
    [InlineData(typeof(InvalidOperationException), typeof(ConflictObjectResult))]
    public async Task Propose_ServiceError_ReturnsExpectedStatus(Type exceptionType, Type expectedResultType)
    {
        var request = SampleRequest();
        var exception = (Exception)Activator.CreateInstance(exceptionType, "Klaida")!;
        _mockService.Setup(s => s.ProposeAsync("user-1", request)).ThrowsAsync(exception);

        var result = await _controller.Propose(request);

        Assert.IsType(expectedResultType, result);
        if (exception is UnauthorizedAccessException)
            Assert.Equal(StatusCodes.Status403Forbidden, ((ObjectResult)result).StatusCode);
    }

    [Fact]
    public async Task GetByConversation_ReturnsOffersAndMapsUnauthorizedAccess()
    {
        _mockService.Setup(s => s.GetByConversationAsync(5, "user-1"))
            .ReturnsAsync([SampleResponse()]);
        _mockService.Setup(s => s.GetByConversationAsync(6, "user-1"))
            .ThrowsAsync(new UnauthorizedAccessException("Neturite prieigos"));

        var success = Assert.IsType<OkObjectResult>(await _controller.GetByConversation(5));
        Assert.Single(Assert.IsType<List<TradeOfferResponse>>(success.Value));

        var forbidden = Assert.IsType<ObjectResult>(await _controller.GetByConversation(6));
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task GetByConversation_Unauthenticated_ReturnsUnauthorized()
    {
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        Assert.IsType<UnauthorizedResult>(await _controller.GetByConversation(5));
        _mockService.Verify(s => s.GetByConversationAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task OfferActions_Unauthenticated_ReturnUnauthorized()
    {
        _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        Assert.IsType<UnauthorizedResult>(await _controller.Accept(1));
        Assert.IsType<UnauthorizedResult>(await _controller.Reject(1));
        Assert.IsType<UnauthorizedResult>(await _controller.Cancel(1));
        _mockService.Verify(s => s.AcceptAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
        _mockService.Verify(s => s.RejectAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
        _mockService.Verify(s => s.CancelAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Accept_ValidOfferAndErrors_ReturnsExpectedResults()
    {
        _mockService.Setup(s => s.AcceptAsync(1, "user-1")).ReturnsAsync(SampleResponse(1));
        _mockService.Setup(s => s.AcceptAsync(2, "user-1"))
            .ThrowsAsync(new KeyNotFoundException("Nerasta"));
        _mockService.Setup(s => s.AcceptAsync(3, "user-1"))
            .ThrowsAsync(new UnauthorizedAccessException("Ne gavėjas"));
        _mockService.Setup(s => s.AcceptAsync(4, "user-1"))
            .ThrowsAsync(new InvalidOperationException("Nebegalioja"));

        Assert.IsType<OkObjectResult>(await _controller.Accept(1));
        Assert.IsType<NotFoundObjectResult>(await _controller.Accept(2));
        var forbidden = Assert.IsType<ObjectResult>(await _controller.Accept(3));
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        Assert.IsType<ConflictObjectResult>(await _controller.Accept(4));
    }

    [Fact]
    public async Task Reject_ValidOfferAndErrors_ReturnsExpectedResults()
    {
        _mockService.Setup(s => s.RejectAsync(1, "user-1")).ReturnsAsync(SampleResponse(1));
        _mockService.Setup(s => s.RejectAsync(2, "user-1"))
            .ThrowsAsync(new KeyNotFoundException("Nerasta"));
        _mockService.Setup(s => s.RejectAsync(3, "user-1"))
            .ThrowsAsync(new UnauthorizedAccessException("Ne gavėjas"));
        _mockService.Setup(s => s.RejectAsync(4, "user-1"))
            .ThrowsAsync(new InvalidOperationException("Nebegalioja"));

        Assert.IsType<OkObjectResult>(await _controller.Reject(1));
        Assert.IsType<NotFoundObjectResult>(await _controller.Reject(2));
        var forbidden = Assert.IsType<ObjectResult>(await _controller.Reject(3));
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        Assert.IsType<BadRequestObjectResult>(await _controller.Reject(4));
    }

    [Fact]
    public async Task Cancel_ValidOfferAndErrors_ReturnsExpectedResults()
    {
        _mockService.Setup(s => s.CancelAsync(1, "user-1")).ReturnsAsync(SampleResponse(1));
        _mockService.Setup(s => s.CancelAsync(2, "user-1"))
            .ThrowsAsync(new KeyNotFoundException("Nerasta"));
        _mockService.Setup(s => s.CancelAsync(3, "user-1"))
            .ThrowsAsync(new UnauthorizedAccessException("Ne dalyvis"));
        _mockService.Setup(s => s.CancelAsync(4, "user-1"))
            .ThrowsAsync(new InvalidOperationException("Nebegalioja"));

        Assert.IsType<OkObjectResult>(await _controller.Cancel(1));
        Assert.IsType<NotFoundObjectResult>(await _controller.Cancel(2));
        var forbidden = Assert.IsType<ObjectResult>(await _controller.Cancel(3));
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        Assert.IsType<BadRequestObjectResult>(await _controller.Cancel(4));
    }
}
