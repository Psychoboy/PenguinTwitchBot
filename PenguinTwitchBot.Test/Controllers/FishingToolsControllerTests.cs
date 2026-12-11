using PenguinTwitchBot.Models.Api.V1;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Commands.Fishing;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Services;

namespace PenguinTwitchBot.Test.Controllers;

public sealed class FishingToolsControllerTests
{
    private static (
        FishingToolsController Controller,
        IFishingAnalyticsService AnalyticsService,
        IFishingShopService ShopService) CreateController(string? webRootPath = null)
    {
        var analytics = Substitute.For<IFishingAnalyticsService>();
        var shop = Substitute.For<IFishingShopService>();
        var help = Substitute.For<IFishingHelpDataService>();
        var env = Substitute.For<IWebHostEnvironment>();
        env.WebRootPath.Returns(webRootPath ?? Path.Combine(Path.GetTempPath(), $"ptb-test-{Guid.NewGuid():N}"));
        var imageProcessor = new ImageProcessingService(NullLogger<ImageProcessingService>.Instance);

        analytics.AnalyzeGameBalance(Arg.Any<DateTime?>(), Arg.Any<DateTime?>())
            .Returns(new FishingBalanceReport { TopGearTotalCost = 5000 });
        analytics.SimulateScenario(Arg.Any<BalanceSimulationScenario>())
            .Returns(new BalanceSimulationResult { FinancialStatus = "Sustainable Growth", NetGoldPerAttempt = 12.5 });
        analytics.CalculateRecommendedPricing(Arg.Any<int>())
            .Returns(new Dictionary<string, int> { ["Pro Rod"] = 1200 });
        shop.GetAllShopItems().Returns([
            new FishingShopItem { Id = Guid.NewGuid(), Name = "Pro Rod", Cost = 800, EquipmentSlot = EquipmentSlot.Rod },
            new FishingShopItem { Id = Guid.NewGuid(), Name = "Worm Bait", Cost = 20, EquipmentSlot = EquipmentSlot.Bait, MaxUses = 5 }
        ]);

        var controller = new FishingToolsController(analytics, shop, help, imageProcessor, env);
        return (controller, analytics, shop);
    }

    [Fact]
    public async Task GetBalanceReport_RejectsInvertedDateRange()
    {
        var (controller, _, _) = CreateController();
        var req = new BalanceReportRequest(DateTime.UtcNow, DateTime.UtcNow.AddDays(-1));

        var result = await controller.GetBalanceReport(req);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task SimulateBalance_RejectsNonFiniteParameters()
    {
        var (controller, _, _) = CreateController();
        var scenario = new BalanceSimulationScenario { LineSnapChance = double.NaN };

        var result = await controller.SimulateBalance(scenario);
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, obj.StatusCode);
    }

    [Fact]
    public async Task PreviewPricing_FiltersOutBaitAndConsumables()
    {
        var (controller, _, _) = CreateController();

        var result = await controller.PreviewPricing(new PricingPreviewRequest(26));
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsType<PricingPreviewResponseDto>(ok.Value);
        Assert.Single(body.Items);
        Assert.Equal("Pro Rod", body.Items[0].ItemName);
        Assert.Equal(400, body.Items[0].Delta);
    }

    [Fact]
    public void GetImageStats_HandlesMissingFishesDirectoryGracefully()
    {
        var (controller, _, _) = CreateController();

        var result = controller.GetImageStats();
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var stats = Assert.IsType<FishingImageStatsDto>(ok.Value);
        Assert.Equal(0, stats.TotalFiles);
        Assert.Equal(0, stats.OriginalImageCount);
    }
}
