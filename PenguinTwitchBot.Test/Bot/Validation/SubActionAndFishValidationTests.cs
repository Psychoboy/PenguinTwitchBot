using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Core.Points;
using PenguinTwitchBot.Bot.Validation;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Models.Commands;
using PenguinTwitchBot.Database.Bot.Models.Fishing;
using PenguinTwitchBot.Database.Bot.Models.Points;
using PenguinTwitchBot.Database.Bot.Models.Timers;
using PenguinTwitchBot.Database.Repository;

namespace PenguinTwitchBot.Test.Bot.Validation
{
    public class SubActionAndFishValidationTests : IDisposable
    {
        private readonly string _fishes = Path.Combine(Path.GetTempPath(), $"fish-validation-{Guid.NewGuid():N}");

        public SubActionAndFishValidationTests() => Directory.CreateDirectory(_fishes);

        public void Dispose() => Directory.Delete(_fishes, recursive: true);

        private static async Task<ValidationResult> ValidateSubActions(params SubActionType[] subActions)
        {
            var db = Substitute.For<IUnitOfWork>();
            db.Actions.GetAllWithDetailsAsync().Returns([new ActionType { Id = Guid.NewGuid(), Name = "Test", SubActions = [.. subActions] }]);
            db.ActionCommands.GetAsync().Returns(new List<ActionCommand>());
            db.DefaultCommands.GetAllAsync().Returns(new List<DefaultCommand>());
            db.TimerGroups.GetAsync().Returns(new List<TimerGroup>());
            var points = Substitute.For<IPointsSystem>();
            points.GetPointTypes().Returns(new List<PointType>());

            var provider = Substitute.For<IServiceProvider>();
            provider.GetService(typeof(IUnitOfWork)).Returns(db);
            provider.GetService(typeof(IPointsSystem)).Returns(points);
            var scope = Substitute.For<IServiceScope>();
            scope.ServiceProvider.Returns(provider);
            var scopeFactory = Substitute.For<IServiceScopeFactory>();
            scopeFactory.CreateScope().Returns(scope);

            return await new ValidationService(scopeFactory, NullLogger<ValidationService>.Instance).ValidateSubActionsAsync();
        }

        [Fact]
        public async Task AlertWithOnlyMedia_IsValid()
        {
            var result = await ValidateSubActions(new AlertType { File = "/media/hype.gif" });

            Assert.Empty(result.Issues);
        }

        [Fact]
        public async Task SubActionRules_MatchTheEditor()
        {
            var result = await ValidateSubActions(
                new AlertType(),
                new SendMessageType(),
                new LogicIfElseType { TrueSubActions = [new SendMessageType()] });

            Assert.Equal(2, result.Issues.Count(issue => issue.Message.EndsWith("Message is required")));
            Assert.All(result.Issues, issue =>
            {
                Assert.Equal(ValidationIssueType.SubActionInvalidConfiguration, issue.IssueType);
                Assert.Equal(ValidationSeverity.Error, issue.Severity);
            });
            Assert.Contains(result.Issues, issue => issue.Message.EndsWith("Alert requires text, a media file, or an audio file"));
        }

        [Fact]
        public async Task MissingReferences_AreReported()
        {
            var result = await ValidateSubActions(
                new ExecuteActionType { ActionId = Guid.NewGuid() },
                new ExecuteDefaultCommandType { CommandName = "gone" });

            Assert.Contains(result.Issues, issue => issue.IssueType == ValidationIssueType.SubActionActionNotFound);
            Assert.Contains(result.Issues, issue => issue.IssueType == ValidationIssueType.SubActionDefaultCommandNotFound);
        }

        private void AddFile(string name, DateTime writtenAt)
        {
            var path = Path.Combine(_fishes, name);
            File.WriteAllBytes(path, [0]);
            File.SetLastWriteTimeUtc(path, writtenAt);
        }

        private void AddProcessed(string baseName, DateTime writtenAt)
        {
            foreach (var size in new[] { "", "_thumbnail", "_small", "_medium", "_large" })
            {
                AddFile($"{baseName}{size}.webp", writtenAt);
            }
        }

        [Fact]
        public void ProcessedFish_HasNoIssues()
        {
            var processedAt = DateTime.UtcNow.AddDays(-1);
            AddFile("trout.jpg", processedAt.AddDays(-1));
            AddProcessed("trout", processedAt);

            Assert.Empty(ValidationService.CreateFishImageIssues([new FishType { Name = "Trout", ImageFileName = "trout.webp" }], _fishes));
        }

        [Fact]
        public void NewerUnprocessedCopy_IsReported()
        {
            var processedAt = DateTime.UtcNow.AddDays(-1);
            AddProcessed("trout", processedAt);
            AddFile("trout.jpg", processedAt.AddHours(1));

            var issue = Assert.Single(ValidationService.CreateFishImageIssues([new FishType { Name = "Trout", ImageFileName = "trout.webp" }], _fishes));

            Assert.Equal(ValidationIssueType.FishImageNotProcessed, issue.IssueType);
            Assert.Contains("trout.jpg", issue.Message);
        }

        [Fact]
        public void MissingOrUnprocessedPictures_AreReported()
        {
            AddFile("pike.png", DateTime.UtcNow);
            var fish = new[]
            {
                new FishType { Name = "Blank" },
                new FishType { Name = "Gone", ImageFileName = "gone.webp" },
                new FishType { Name = "Pike", ImageFileName = "pike.png" },
                new FishType { Name = "Hidden", Enabled = false }
            };

            var issues = ValidationService.CreateFishImageIssues(fish, _fishes);

            Assert.Equal(3, issues.Count);
            Assert.Equal(ValidationIssueType.FishImageMissing, issues.Single(i => i.EntityName == "Blank").IssueType);
            Assert.Equal(ValidationIssueType.FishImageMissing, issues.Single(i => i.EntityName == "Gone").IssueType);
            Assert.Equal(ValidationIssueType.FishImageNotProcessed, issues.Single(i => i.EntityName == "Pike").IssueType);
        }

        [Fact]
        public void SharedPicture_IsANote()
        {
            AddProcessed("carp", DateTime.UtcNow);

            var issue = Assert.Single(ValidationService.CreateFishImageIssues(
                [
                    new FishType { Id = Guid.NewGuid(), Name = "Carp", ImageFileName = "carp.webp" },
                    new FishType { Id = Guid.NewGuid(), Name = "Golden Carp", ImageFileName = "carp_medium.webp" }
                ],
                _fishes));

            Assert.Equal(ValidationIssueType.FishImageShared, issue.IssueType);
            Assert.Equal(ValidationSeverity.Info, issue.Severity);
        }
    }
}
