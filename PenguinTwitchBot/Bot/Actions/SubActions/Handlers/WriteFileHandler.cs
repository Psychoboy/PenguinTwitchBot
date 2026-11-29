using PenguinTwitchBot.Database.Bot.Actions.SubActions.Types;
using PenguinTwitchBot.Bot.Queues;
using System.Collections.Concurrent;

namespace PenguinTwitchBot.Bot.Actions.SubActions.Handlers
{
    public class WriteFileHandler() : SubActionHandlerBase<WriteFileType>
    {
        public override SubActionTypes SupportedType => SubActionTypes.WriteFile;

        protected override async Task<SubActionResult> ExecuteTypedAsync(WriteFileType writeFileType, ConcurrentDictionary<string, string> variables, ActionExecutionContext? context, int subActionIndex)
        {

            if (string.IsNullOrEmpty(writeFileType.File))
            {
                return SubActionResult.Failure(writeFileType, "File path is empty in WriteFile sub action");
            }

            writeFileType.Text = VariableReplacer.ReplaceVariables(writeFileType.Text, variables);
            if (writeFileType.Append)
            {
                await File.AppendAllTextAsync(writeFileType.File, Environment.NewLine + writeFileType.Text);
            }
            else
            {
                await File.WriteAllTextAsync(writeFileType.File, Environment.NewLine + writeFileType.Text);
            }
            return SubActionResult.Completed();
        }
    }
}

