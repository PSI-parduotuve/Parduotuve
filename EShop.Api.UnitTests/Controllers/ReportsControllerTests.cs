using EShop.Api.Controllers;
using EShop.Api.DTO;
using EShop.Api.Services;
using EShop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EShop.Api.UnitTests.Controllers;

public class ReportsControllerTests
{
    [Fact]
    public async Task ReportItem_EmptyReason_ReturnsBadRequest()
    {
        var mockService = new Mock<IReportService>();
        var controller = new ReportsController(mockService.Object)
        {
            ControllerContext = TestHelpers.CreateControllerContext("user-1")
        };

        var result = await controller.ReportItem(1, new CreateReportRequest("  "));

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ReportItem_DuplicateReport_ReturnsConflict()
    {
        var mockService = new Mock<IReportService>();
        mockService.Setup(s => s.ReportItemAsync(1, "user-1", "Spamas"))
            .ThrowsAsync(new ModerationException(default, "Jau pranesta"));

        var controller = new ReportsController(mockService.Object)
        {
            ControllerContext = TestHelpers.CreateControllerContext("user-1")
        };

        var result = await controller.ReportItem(1, new CreateReportRequest("Spamas"));

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task DismissReport_ExistingReport_ReturnsNoContent()
    {
        var mockService = new Mock<IReportService>();
        mockService.Setup(s => s.DismissAsync(5)).ReturnsAsync(true);

        var controller = new ReportsController(mockService.Object)
        {
            ControllerContext = TestHelpers.CreateControllerContext("moderator-1", "Moderator")
        };

        var result = await controller.DismissReport(5);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task GetReportedItemsAndComments_ReturnQueuesForModerator()
    {
        var mockService = new Mock<IReportService>();
        mockService.Setup(service => service.GetReportedItemsAsync())
            .ReturnsAsync(new List<ReportedItemResponse>
            {
                new(1, "Striukė", null, "owner-1", 1, [])
            });
        mockService.Setup(service => service.GetReportedCommentsAsync())
            .ReturnsAsync(new List<ReportedCommentResponse>
            {
                new(10, 1, "Striukė", "Netinkamas komentaras", 1, [])
            });
        var controller = new ReportsController(mockService.Object)
        {
            ControllerContext = TestHelpers.CreateControllerContext("moderator-1", "Moderator")
        };

        var itemsResult = await controller.GetReportedItems();
        var commentsResult = await controller.GetReportedComments();

        var itemsOk = Assert.IsType<OkObjectResult>(itemsResult.Result);
        var commentsOk = Assert.IsType<OkObjectResult>(commentsResult.Result);
        Assert.Single(Assert.IsType<List<ReportedItemResponse>>(itemsOk.Value));
        Assert.Single(Assert.IsType<List<ReportedCommentResponse>>(commentsOk.Value));
    }
}