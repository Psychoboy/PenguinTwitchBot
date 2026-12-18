# How actions work

An **action** is something the bot does for you. It has two parts:

- **Triggers** decide when it runs: a command, a follow, a raid, a channel point reward, a timer.
- **Steps** decide what happens: send a message, play a sound, switch an OBS scene. The dashboard calls them **sub-actions**.

New to this? [Make your first command](/guides/first-command) first. These pages are the detail behind it.

| Page | What's in it |
|---|---|
| [Triggers](/actions/triggers) | Everything that can start an action, and how to narrow it down |
| [Steps](/actions/sub-actions) | Everything an action can do, with every setting |
| [Variables](/actions/variables) | Putting names, amounts and sums into messages |
| [Examples](/actions/examples) | Complete actions to copy |
| [Commands and keywords](/actions/commands) | Who can use a command, how often, and every other kind of command |
| [Timers](/actions/timers) | Messages and actions that repeat |
| [Counters](/actions/counters) | Deaths, wins and anything else you count |
| [Queues and history](/actions/queues-and-history) | Stopping actions from overlapping, and finding out what went wrong |

## Make an action

**With a recipe.** In **Actions → Manage Actions**, click **Create from Recipe**, choose one and fill in the form. Recipes cover chat replies, sounds, alerts, reminders, raffles, points and more. They make ordinary actions, so you can change anything afterwards.

**From scratch:**

1. In **Actions → Manage Actions**, click **New Action**. Give it a name.
2. Under **Triggers**, click **Add Trigger** and choose what starts it. An action can have several.
3. Under **SubActions**, click **Add SubAction** and choose the first thing it should do. Add more, and use the arrows to put them in order.
4. Click **Save**, then **Test**.

If you switch actions or leave the page with unsaved changes, the bot asks before discarding them.

## Settings

| Setting | Default | What it does |
|---|---|---|
| Action Name | | Shown in lists and history. It's also part of the address a [Stream Deck](/guides/stream-deck) can use |
| Group | | Keeps the list tidy. It changes nothing else |
| Queue Name | `Default` | Which [queue](/actions/queues-and-history) runs it. Choose a blocking queue for actions that mustn't overlap |
| Enabled | On | Off means nothing can start it |
| Random Action | Off | Runs **one** of the steps instead of all of them |
| Concurrent | Off | Starts all the steps at the same moment |
| Online Only | Off | Skips the action when you aren't live. Turn it off while you're testing |

### Random Action

Each time, the bot picks one enabled step. It uses every step once before repeating any, so ten jokes means ten different jokes in a row.

To run several steps for each choice, make one action per choice, then a random action whose steps are all **Execute Action**.

### Concurrent

Useful when a sound and an alert should start together. Steps can't rely on each other, because none waits for another: a variable set in one may not be ready in the next. **Break** does nothing here.

## What happens when it runs

1. The trigger fires and passes on its [variables](/actions/variables), such as who it was.
2. The action joins its queue, and starts when it's its turn.
3. Enabled steps run from top to bottom. Each one finishes before the next starts.
4. Steps can create variables for the steps below them.

A step is skipped if it's turned off, or if it belongs to a feature you've turned off.

## When something goes wrong

If a step fails, the action stops there. The steps after it don't run.

You can add steps that run when that happens, under **Catch SubActions**, with **Add Catch Sub-Action**. They can use `%ActionErrorMessage%`, which explains the problem.

::: warning Catch steps only run for mistakes a viewer can make
They run when one of these fails:

- **Check Points, Gift Points, Manage Points:** the viewer wasn't found, the amount wasn't valid, or they don't have enough
- **TTS:** the message was blocked
- **Get or Set Global Variable:** no name was given
- **Fishing - Modify Fish** and **Fishing Give Item**

Anything else, such as OBS not being connected or a web address that doesn't answer, stops the action without running them. Look in [History](/actions/queues-and-history#history) for those.
:::

For example, Catch steps can send your own message [when someone can't afford a command](/actions/examples#charge-points-for-a-command).

## Testing

**Test** runs the action straight away, with you as the viewer. It saves nothing and needs no trigger.

A test only has `%user%`, `%userName%` and an empty `%rawInput%`. Anything else the trigger would give you, such as `%args%` or `%viewers%`, shows up as typed. That's normal. To test those, use the real command in chat.

Nothing happened? Open **History** from the action's menu to see each step and its error.

## Copy, share and back up

- **Duplicate,** in the action's menu, makes a copy to change.
- **Export** saves actions to a file, and **Import** loads them. When you import, the bot asks what to do about commands, keywords and timers it can't match.
- Everything is also in the bot's [backups](/running/backups).

Only import files from people you trust, and read the steps before you turn the action on. An action can write files and call web addresses.

## Check for problems

**Validate** on Manage Actions looks through your actions for things that can't work, such as a step pointing at a deleted action or an OBS connection that's gone.

## Start an action from somewhere else

Each action has its own web address, so a [Stream Deck, a macro pad or a script](/guides/stream-deck) can start it. Choose **API URL** in the action's menu.
