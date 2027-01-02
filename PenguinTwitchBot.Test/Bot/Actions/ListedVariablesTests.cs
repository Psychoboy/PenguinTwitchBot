using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PenguinTwitchBot.Bot.Actions;
using PenguinTwitchBot.Bot.Actions.SubActions;
using PenguinTwitchBot.Bot.Actions.Triggers;
using PenguinTwitchBot.Bot.Actions.Utilities;
using PenguinTwitchBot.Bot.Actions.Variables;
using PenguinTwitchBot.Bot.Events.Chat;
using PenguinTwitchBot.Bot.Overlay.TwitchVotes;
using PenguinTwitchBot.Bot.TwitchServices;
using PenguinTwitchBot.Database.Bot.Actions;
using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Database.Bot.Actions.Triggers.Configurations;
using PenguinTwitchBot.Database.Bot.Models.Actions.Triggers;

namespace PenguinTwitchBot.Test.Bot.Actions
{
    /// <summary>
    /// Fails when the bot sets a variable that the editor's "available variables" list doesn't show.
    /// Fix a failure by adding the variable to ActionVariableResolver or the matching trigger resolver.
    /// </summary>
    public class ListedVariablesTests
    {
        private static readonly Lazy<VariableWriteScanner> LazyScanner = new(() => new VariableWriteScanner());
        private static VariableWriteScanner Scanner => LazyScanner.Value;

        // Internal bookkeeping that isn't meant for messages.
        private static readonly HashSet<string> Internal = new(StringComparer.OrdinalIgnoreCase)
        {
            "OriginalEventArgs", "Fragments", "SkipLock", "FromOwnChannel", "FromAlias", "MessageId",
            "IsWhisper", "IsDiscord", "DiscordMention", "Color", "ResolvedColor",
            // Second spellings of TotalDrops, WinnerCount and WinnersSummary.
            "total_drops", "winner_count", "winners_summary"
        };

        // Set, but always blank, false or a placeholder there.
        private static bool IsPlaceholder(string source, string variable) => source switch
        {
            nameof(TriggerTypes.FishingAccident) => variable.StartsWith("fish_"),
            nameof(TriggerTypes.FishingTournamentStart) => variable.StartsWith("fishing_tournament_reward_")
                || variable is "fishing_tournament_podium_summary" or "fishing_tournament_end_message"
                    or "fishing_tournament_tts_podium" or "fishing_tournament_tts_message",
            "ChannelUnban" => variable == "BanEndsAt",
            _ => variable == "IsHit" && source.StartsWith("golf /")
        };

        [Fact]
        public async Task SubActions_ListEveryVariableTheySet()
        {
            var types = typeof(ISubActionHandler).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(ISubActionHandler).IsAssignableFrom(t))
                .ToDictionary(t => t.Name, HandledType);
            var missing = new List<string>();
            var found = 0;

            foreach (var handler in Scanner.Classes.Where(c => types.GetValueOrDefault(c.Identifier.Text) != null))
            {
                var method = handler.Members.OfType<MethodDeclarationSyntax>()
                    .FirstOrDefault(m => m.Identifier.Text is "ExecuteTyped" or "ExecuteTypedAsync" or "ExecuteAsync");
                var parameter = method?.ParameterList.Parameters.FirstOrDefault(p => p.Type!.ToString().StartsWith("ConcurrentDictionary"));
                if (parameter == null) continue;

                var written = Scanner.WrittenTo(method!, parameter.Identifier.Text);
                found += written.Count;
                var type = types[handler.Identifier.Text]!;
                if (type == typeof(LogicIfElseType)) continue; // Runs other sub-actions, which list their own.
                var subAction = (SubActionType)Activator.CreateInstance(type)!;
                AddMissing(missing, type.Name, written, await ListedAsync([], [subAction]));
            }

            Assert.True(found > 100, $"Only found {found} variables, so the scanner is no longer reading the handlers.");
            AssertNoneMissing(missing);
        }

        [Fact]
        public async Task DefaultCommandEvents_ListEveryVariableTheySet()
        {
            var written = new Dictionary<(string Command, string Event), HashSet<string>>();
            foreach (var call in Scanner.CallsTo("TriggerDefaultCommandEventAsync"))
            {
                var arguments = call.ArgumentList.Arguments;
                if (arguments.Count < 4) continue;
                var command = Scanner.Text(arguments[0].Expression);
                Assert.True(command != null, $"Can't read the command name in {call.SyntaxTree.FilePath}");

                var sites = Scanner.ParameterIndex(arguments[1].Expression) is { } eventIndex
                    ? Scanner.CallersOf(call).Select(c => (Event: c.ArgumentList.Arguments[eventIndex].Expression,
                        Keys: c.ArgumentList.Arguments.SelectMany(a => Scanner.PassedTo(a.Expression)).ToHashSet()))
                    : [(arguments[1].Expression, Scanner.PassedTo(arguments[3].Expression))];
                var shared = Scanner.PassedTo(arguments[3].Expression, followCallers: false);

                foreach (var site in sites)
                {
                    var events = Scanner.MembersOf(site.Event, nameof(DefaultCommandEventTypes)).ToList();
                    Assert.True(events.Count > 0, $"Can't read the event type in {call.SyntaxTree.FilePath}");
                    foreach (var name in events)
                    {
                        var eventType = (string)typeof(DefaultCommandEventTypes).GetField(name)!.GetValue(null)!;
                        if (!written.TryGetValue((command!, eventType), out var keys))
                            written[(command!, eventType)] = keys = new(StringComparer.OrdinalIgnoreCase);
                        keys.UnionWith(site.Keys);
                        keys.UnionWith(shared);
                    }
                }
            }

            var missing = new List<string>();
            var neverSet = new List<string>();
            var alwaysListed = await ListedAsync([new TriggerType { Type = TriggerTypes.Command, Name = "test" }], []);
            foreach (var ((command, eventType), keys) in written)
            {
                var configuration = System.Text.Json.JsonSerializer.Serialize(
                    new DefaultCommandTriggerConfiguration { DefaultCommandName = command, EventType = eventType });
                var trigger = new TriggerType { Type = TriggerTypes.DefaultCommand, Name = eventType, Configuration = configuration };
                var listed = await ListedAsync([trigger], []);
                AddMissing(missing, $"{command} / {eventType}", keys, listed);

                // Starship builds some names at runtime, so the scanner can't tell which of its variables are never set.
                var unset = listed.Except(keys, StringComparer.OrdinalIgnoreCase).Except(alwaysListed, StringComparer.OrdinalIgnoreCase).Order().ToList();
                if (command != "starship" && unset.Count > 0) neverSet.Add($"{command} / {eventType}: {string.Join(", ", unset)}");
            }

            Assert.True(written.Count > 50, $"Only found {written.Count} events, so the scanner is no longer reading the games.");
            AssertNoneMissing(missing);
            Assert.True(neverSet.Count == 0, "Listed under available variables but never set by the bot:\n" + string.Join("\n", neverSet.Order()));
        }

        [Fact]
        public async Task OtherTriggers_ListEveryVariableTheySet()
        {
            TriggerTypes[] checkedElsewhere = [TriggerTypes.DefaultCommand, TriggerTypes.TwitchEvent, TriggerTypes.Command, TriggerTypes.Keyword, TriggerTypes.Manual];
            var written = Enum.GetValues<TriggerTypes>().Except(checkedElsewhere)
                .ToDictionary(t => t, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));

            foreach (var call in Scanner.CallsTo("EnqueueAction"))
            {
                var keys = Scanner.PassedTo(call.ArgumentList.Arguments[0].Expression);
                foreach (var type in TriggerTypesFor(call))
                {
                    if (written.TryGetValue(type, out var known)) known.UnionWith(keys);
                }
            }

            var missing = new List<string>();
            foreach (var (type, keys) in written)
            {
                Assert.True(keys.Count > 0, $"Found no variables for {type}, so the scanner can't see where it runs.");
                AddMissing(missing, type.ToString(), keys, await ListedAsync([new TriggerType { Type = type, Name = type.ToString() }], []));
            }
            AssertNoneMissing(missing);
        }

        [Fact]
        public async Task TwitchEvents_ListEveryVariableTheySet()
        {
            string? eventName = null;
            ConcurrentDictionary<string, string>? sent = null;
            var management = Substitute.For<IActionManagementService>();
            management.GetActionsByTriggerTypeAndNameEnabledAsync(default, default!).ReturnsForAnyArgs(call =>
            {
                eventName = call.ArgAt<string>(1);
                return [new ActionType { Triggers = [new TriggerType { Type = TriggerTypes.TwitchEvent, Name = eventName, Enabled = true }] }];
            });
            var runner = Substitute.For<IAction>();
            runner.WhenForAnyArgs(r => r.EnqueueAction(default!, default!)).Do(call => sent = call.ArgAt<ConcurrentDictionary<string, string>>(0));
            await using var services = new ServiceCollection().AddSingleton(management).AddSingleton(runner).BuildServiceProvider();
            var handler = new TwitchEventActionHandler(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<TwitchEventActionHandler>.Instance);

            var missing = new List<string>();
            foreach (var method in typeof(ITwitchEventActionHandler).GetMethods().Where(m => m.ReturnType == typeof(Task)))
            {
                foreach (var arguments in SampleArguments(method))
                {
                    sent = null;
                    await (Task)method.Invoke(handler, arguments)!;
                    Assert.True(sent != null, $"{method.Name} didn't run its action.");
                    var trigger = new TriggerType { Type = TriggerTypes.TwitchEvent, Name = eventName! };
                    AddMissing(missing, eventName!, sent.Keys.Where(k => !k.EndsWith("EventArgs")), await ListedAsync([trigger], []));
                }
            }
            AssertNoneMissing(missing);
        }

        [Theory]
        [InlineData(TriggerTypes.Command)]
        [InlineData(TriggerTypes.Keyword)]
        [InlineData(TriggerTypes.DefaultCommand)]
        public async Task Commands_ListEveryVariableTheySet(TriggerTypes type)
        {
            var written = CommandEventArgsConverter.ToDictionary(new CommandEventArgs { Args = ["one"], Arg = "one" }).Keys;
            var missing = new List<string>();
            AddMissing(missing, type.ToString(), written, await ListedAsync([new TriggerType { Type = type, Name = "test" }], []));
            AssertNoneMissing(missing);
        }

        private static IEnumerable<TriggerTypes> TriggerTypesFor(InvocationExpressionSyntax call)
        {
            var method = VariableWriteScanner.MethodOf(call)!;
            // Timers find their actions by timer group instead of by trigger type.
            if (method.Parent is ClassDeclarationSyntax { Identifier.Text: "AutoTimers" }) return [TriggerTypes.Timer];
            return method.DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(i => i.Expression.ToString().EndsWith("GetActionsByTriggerTypeAndNameEnabledAsync"))
                .SelectMany(i => Scanner.MembersOf(i.ArgumentList.Arguments[0].Expression, nameof(TriggerTypes)))
                .Select(Enum.Parse<TriggerTypes>);
        }

        private static IEnumerable<object?[]> SampleArguments(MethodInfo method)
        {
            var parameters = method.GetParameters();
            if (parameters.Length == 0) return [[]];
            if (method.Name == nameof(ITwitchEventActionHandler.HandleVoteEventAsync)) return VoteEvents();
            var sample = Activator.CreateInstance(parameters[0].ParameterType)!;
            if (sample is not PenguinTwitchBot.Bot.Events.SubscriptionEventArgs) return [[sample]];
            return [[sample], [new PenguinTwitchBot.Bot.Events.SubscriptionEventArgs { IsRenewal = true }]];
        }

        private static IEnumerable<object?[]> VoteEvents()
        {
            foreach (var info in TwitchEventTypeInfo.GetAvailableEvents().Where(e => e.Name.StartsWith("ChannelPoll") || e.Name.StartsWith("ChannelPrediction")))
            {
                var variables = TwitchVoteEvents.Variables(new TwitchVote
                {
                    Kind = info.Name.StartsWith("ChannelPoll") ? TwitchVoteKind.Poll : TwitchVoteKind.Prediction,
                    Id = "1",
                    Title = "Test",
                    Options = [new TwitchVoteOption("1", "Yes", "", 1, 1)],
                    State = info.Name.EndsWith("End") ? TwitchVoteState.Ended : TwitchVoteState.Active
                });
                if (TwitchVoteEvents.IsEndingSoon(info.Name)) variables["SecondsRemaining"] = TwitchVoteEvents.DefaultSecondsRemaining.ToString();
                if (info.Name.EndsWith("LeadChanged")) variables["PreviousLeader"] = "No";
                yield return [info.Name, variables];
            }
        }

        private static Type? HandledType(Type? handler)
        {
            for (; handler != null; handler = handler.BaseType)
            {
                var argument = handler.GenericTypeArguments.FirstOrDefault(a => typeof(SubActionType).IsAssignableFrom(a));
                if (argument != null) return argument;
            }
            return null;
        }

        private static async Task<HashSet<string>> ListedAsync(TriggerType[] triggers, SubActionType[] subActions)
        {
            var resolver = new ActionVariableResolver(Substitute.For<IServiceScopeFactory>(), NullLogger<ActionVariableResolver>.Instance);
            var listed = await resolver.ResolveVariablesAsync(null, triggers, subActions);
            return listed.Select(v => v.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private static void AddMissing(List<string> missing, string source, IEnumerable<string> written, HashSet<string> listed)
        {
            var names = written.Where(k => !listed.Contains(k) && !Internal.Contains(k) && !IsPlaceholder(source, k)).Order().ToList();
            if (names.Count > 0) missing.Add($"{source}: {string.Join(", ", names)}");
        }

        private static void AssertNoneMissing(List<string> missing) =>
            Assert.True(missing.Count == 0, "Set by the bot but not listed under available variables:\n" + string.Join("\n", missing.Order()));
    }
}
