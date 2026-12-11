namespace PenguinTwitchBot.Bot.Commands.Games.Common
{
    public static class DropGameEntryBlock
    {
        public const string Closing = "Closing";
        public const string LastCall = "LastCall";
        public const string EntryLimit = "EntryLimit";
        public const string BallInMotion = "BallInMotion";
        public const string BallSunk = "BallSunk";

        public static (int UsedEntries, int MaxEntries, bool CanEnter, string? BlockedReason) Describe(
            (int Used, int Max, bool CanEnter) status, bool withinLastCall = false)
        {
            if (!status.CanEnter)
            {
                var limitReached = status.Max > 0 && status.Used >= status.Max;
                return (status.Used, status.Max, false, limitReached ? EntryLimit : Closing);
            }

            return withinLastCall
                ? (status.Used, status.Max, false, LastCall)
                : (status.Used, status.Max, true, null);
        }
    }
}
