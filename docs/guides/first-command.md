# Make your first command

You'll make `!discord`, which replies with your invite link.

1. In the dashboard, open **Actions → Manage Actions** and click **Create from Recipe**.
2. Choose **Chat command reply**.
3. Fill in:
   - **Action name:** Discord link
   - **Command:** `discord` (without the `!`)
   - **Message:** `Join us, %user%! https://discord.gg/yourlink`
4. Click **Next**, check the summary, and click **Create action**.
5. Type `!discord` in your chat.

`%user%` became the name of whoever typed it.

![Choosing a recipe](/screenshots/recipes.png)

## What an action is

Nearly everything the bot does is an **action**, made of two parts:

- **Triggers** say when it runs: a command, a follow, a raid, a channel point reward, a timer.
- **Sub-actions** say what happens, in order: send a message, play a sound, show an alert, switch an OBS scene.

Recipes build actions for you. Open any action to add more steps. For example, add a **Play Sound** step to `!discord` and it does both.

## Useful variables

Put these in any message. The editor's **Available Variables** button lists every one you can use at that point.

| Variable | Becomes |
|---|---|
| `%user%` | The viewer's display name |
| `%args%` | Everything typed after the command |
| `%target%` | The first word after the command, without `@` |
| `%targetorself%` | The same, or the viewer's own name if they typed nothing |
| `%random(1, 100)%` | A random number |

So a hug command is: `%user% gives %args% a big hug!`

## Who can use it, and how often

Open **Commands → Action Commands** to set a minimum rank (such as Subscriber or Moderator), a cooldown for each viewer, and one for everybody.

## Commands you already have

The bot comes with many commands, from `!so` for shoutouts to `!quote`. See and rename them under **Commands → Default Commands**. Your viewers can see the full list on the bot's **Commands** page.

## Messages on a timer

Choose the **Timed announcements** recipe. Set how often it runs, and how many chat messages must come first, so the bot doesn't talk to an empty room. Add up to five messages and it picks one each time.

**More:** [Managing actions](/reference/features/actions/manage-actions) · [Triggers and sub-actions](/reference/features/actions/triggers-subactions) · [Counters](/reference/features/actions/counters-overview)
