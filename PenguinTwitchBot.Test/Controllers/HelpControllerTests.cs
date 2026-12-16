using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using NSubstitute;
using PenguinTwitchBot.Controllers.Api.V1;
using PenguinTwitchBot.Services;
using Xunit;

namespace PenguinTwitchBot.Test.Controllers;

public class HelpControllerTests
{
    private readonly IHelpContentService _help = Substitute.For<IHelpContentService>();

    private static int StatusOf<T>(ActionResult<T> result) =>
        result.Result is IStatusCodeActionResult status ? status.StatusCode ?? 0 : StatusCodes.Status200OK;

    private static T ValueOf<T>(ActionResult<T> result) =>
        Assert.IsAssignableFrom<T>(Assert.IsAssignableFrom<ObjectResult>(result.Result).Value);

    private static HelpContentService RealService()
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.WebRootPath.Returns(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "PenguinTwitchBot", "wwwroot")));
        return new HelpContentService(env);
    }

    [Fact]
    public async Task GetTopic_UnknownOrOversizedIdReturns404()
    {
        var controller = new HelpController(_help);

        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.GetTopic("missing")));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(await controller.GetTopic(new string('x', 65))));
        await _help.Received(1).GetTopicAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task GetTopic_MapsIconsToNamesAndRendersMarkdown()
    {
        _help.GetTopicAsync("demo").Returns(new HelpTopic("demo", "Demo Guide", "Security",
        [
            new HelpTabItem("Basics", "YouTube", "> [!TIP]\n> **Bold** tip"),
            new HelpTabItem("Other", "NotARealIcon", "Plain"),
        ]));

        var topic = ValueOf(await new HelpController(_help).GetTopic("demo"));

        Assert.Equal(("demo", "Demo Guide", "Security"), (topic.Id, topic.Title, topic.Icon));
        Assert.Equal(["YouTube", HelpController.FallbackIcon], topic.Tabs.Select(t => t.Icon));
        Assert.Contains("markdown-alert", topic.Tabs[0].Html);
        Assert.Contains("<strong>Bold</strong>", topic.Tabs[0].Html);
    }

    [Fact]
    public async Task GetTopic_LinksToTheFullGuideWhenATabHasOne()
    {
        _help.GetTopicAsync("demo").Returns(new HelpTopic("demo", "Demo Guide", "Security",
        [
            new HelpTabItem("Guide", "Info", "Text", "actions/timers.md", "actions/timers"),
            new HelpTabItem("Reference", "Info", "Text", "backups/restore.md"),
        ]));

        var topic = ValueOf(await new HelpController(_help).GetTopic("demo"));

        Assert.Equal(["actions/timers", "reference/features/backups/restore"], topic.Tabs.Select(t => t.DocsPath));
    }

    [Fact]
    public async Task GetTopic_EveryDefinedTopicHasContentAndKnownIcons()
    {
        var service = RealService();
        var controller = new HelpController(service);

        Assert.NotEmpty(service.TopicIds);
        foreach (var id in service.TopicIds)
        {
            var topic = ValueOf(await controller.GetTopic(id));
            Assert.NotEqual(HelpController.FallbackIcon, topic.Icon);
            Assert.NotEmpty(topic.Tabs);
            foreach (var tab in topic.Tabs)
            {
                Assert.NotEqual(HelpController.FallbackIcon, tab.Icon);
                Assert.DoesNotContain("is being prepared", tab.Html);
            }
        }
    }

    [Fact]
    public void GetMarkdownGuide_ReturnsRenderedExamplesForEverySection()
    {
        var guide = ValueOf(new HelpController(_help).GetMarkdownGuide());

        Assert.Equal(MarkdownGuideCatalog.Sections.Select(s => s.Title), guide.Sections.Select(s => s.Title));
        Assert.All(guide.Sections, s => Assert.All(s.Examples, e => Assert.False(string.IsNullOrWhiteSpace(e.Html))));
        var table = guide.Sections.SelectMany(s => s.Examples).Single(e => e.Title == "Table");
        Assert.Contains("<table", table.Html);
    }
}
