using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class RandomIntHandler() : SyncSubActionHandlerBase<RandomIntType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.RandomInt;

        protected override SubActionResult ExecuteTyped(RandomIntType randomInt, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            var value = RandomNumberGenerator.GetInt32(randomInt.Min, randomInt.Max + 1);
            variables["random_int"] = value.ToString();

            return SubActionResult.Completed();
        }
    }
}
