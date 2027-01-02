using System.Collections.Concurrent;
using System.Globalization;

namespace PenguinTwitchBot.Bot.Overlay.TwitchVotes;

/// <summary>Names and variables of the poll and prediction triggers.</summary>
public static class TwitchVoteEvents
{
    public const string PollBegin = "ChannelPollBegin";
    public const string PollEndingSoon = "ChannelPollEndingSoon";
    public const string PollLeadChanged = "ChannelPollLeadChanged";
    public const string PollEnd = "ChannelPollEnd";
    public const string PredictionBegin = "ChannelPredictionBegin";
    public const string PredictionEndingSoon = "ChannelPredictionEndingSoon";
    public const string PredictionLeadChanged = "ChannelPredictionLeadChanged";
    public const string PredictionLock = "ChannelPredictionLock";
    public const string PredictionEnd = "ChannelPredictionEnd";

    public const int DefaultSecondsRemaining = 30;

    public static string Begin(TwitchVoteKind kind) => kind == TwitchVoteKind.Poll ? PollBegin : PredictionBegin;
    public static string EndingSoon(TwitchVoteKind kind) => kind == TwitchVoteKind.Poll ? PollEndingSoon : PredictionEndingSoon;
    public static string LeadChanged(TwitchVoteKind kind) => kind == TwitchVoteKind.Poll ? PollLeadChanged : PredictionLeadChanged;
    public static string End(TwitchVoteKind kind) => kind == TwitchVoteKind.Poll ? PollEnd : PredictionEnd;

    public static bool IsEndingSoon(string? eventName) => eventName is PollEndingSoon or PredictionEndingSoon;

    public static ConcurrentDictionary<string, string> Variables(TwitchVote vote)
    {
        var isPoll = vote.Kind == TwitchVoteKind.Poll;
        var countName = isPoll ? "Votes" : "Points";
        var leaders = vote.Leaders;
        var winners = vote.Winners;
        var variables = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Title"] = vote.Title,
            ["OptionCount"] = Text(vote.Options.Count),
            ["DurationSeconds"] = Text(vote.ClosesAt is { } closes ? Math.Max(0, (long)Math.Round((closes - vote.StartedAt).TotalSeconds)) : 0),
            [$"Total{countName}"] = Text(vote.Total),
            ["Leader"] = Names(leaders),
            [$"Leader{countName}"] = Text(leaders.Count > 0 ? leaders[0].Count : 0),
            ["LeaderPercent"] = leaders.Count > 0 ? Percent(vote, leaders[0]) : "0",
            ["IsTie"] = (vote.State == TwitchVoteState.Ended ? winners.Count > 1 : leaders.Count > 1) ? "true" : "false"
        };
        if (vote.State == TwitchVoteState.Ended)
        {
            variables["Status"] = vote.Status;
            variables["Winner"] = Names(winners);
            variables[$"Winner{countName}"] = Text(winners.Count > 0 ? winners[0].Count : 0);
            variables["WinnerPercent"] = winners.Count > 0 ? Percent(vote, winners[0]) : "0";
        }
        if (!isPoll) variables["TotalUsers"] = Text(vote.Options.Sum(o => o.Users));

        for (var i = 0; i < vote.Options.Count; i++)
        {
            var option = vote.Options[i];
            variables[$"Option{i + 1}"] = option.Title;
            variables[$"Option{i + 1}{countName}"] = Text(option.Count);
            variables[$"Option{i + 1}Percent"] = Percent(vote, option);
            if (!isPoll) variables[$"Option{i + 1}Users"] = Text(option.Users);
        }

        return variables;
    }

    private static string Names(IEnumerable<TwitchVoteOption> options) => string.Join(" & ", options.Select(o => o.Title));
    private static string Percent(TwitchVote vote, TwitchVoteOption option) => Text((long)Math.Round(vote.Percent(option), MidpointRounding.AwayFromZero));
    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
