# Commands and keywords

Everything that answers chat is under **Commands**:

| Page | What it's for |
|---|---|
| **Action Commands** | Commands you make. Each one starts an [action](/actions/) |
| **Keywords** | Words that start an action without a `!` |
| **Default Commands** | The ones that come with the bot |
| **Audio Commands** | Commands that play one sound |
| **Aliases** | Second names for a command |
| **External Commands** | Commands another bot answers, listed for your viewers |
| **Command Cooldowns** | What's cooling down now |

## Action commands

Recipes make the command and the action together. To do it by hand:

1. In **Actions → Manage Actions**, open the action and click **Add Trigger → Chat Command**.
2. Choose the command, or click **Create New** to make one right there. Type the name without `!`, and click **Create**.
3. Click **Add Trigger**.

You can also make commands first under **Commands → Action Commands → New Action Command**.

If several actions use the same command, all of them run.

### Settings

These are the same for every kind of command.

| Setting | Default | What it does |
|---|---|---|
| Command Name | | What people type, without `!` |
| Category, Description | | Shown on your public commands page |
| User Min / Max (sec) | 0 | How long **one viewer** waits before using it again |
| Global Min / Max (sec) | 0 | How long **everyone** waits |
| Minimum Rank | Viewer | [Who can use it](#who-can-use-it) |
| Specific Ranks Allowed | | Only these exact ranks |
| Specific Single User, Add Allowed User | | Only these people |
| Point Cost, Point Type | 0 | [What it costs to use](#point-cost) |
| Disabled | Off | Turns the command off |
| Say Cooldown | On | Tells the viewer how long is left when they use it too soon |
| Exclude from UI | Off | Hides it from your public commands page |
| Source Only | On | Ignores people typing it in other channels during a shared chat |

::: warning A setting that does nothing yet
**Say Rank Requirement** has no effect. Someone without the right rank gets no answer.
:::

### Cooldowns

Set only the minimum for a fixed wait. Set the maximum too, and the bot picks a random wait between them each time.

The cooldown starts as soon as the bot accepts the command, even if the action then fails. To give it back, add a **Reset Cooldowns** step.

**Commands → Command Cooldowns** lists everything that's waiting. Click **Reset** to clear one.

### Point cost

Set **Point Cost** and choose a **Point Type**, and the bot takes that many points each time someone uses the command. Without a point type, it's free.

- Points are taken only after the rank and cooldown checks pass.
- If someone doesn't have enough, the bot tells them the price. Nothing runs and no cooldown starts.
- If a built-in command turns the request down, such as a game that's already running, the points are given back.
- If your own action fails partway through, the points are **not** given back. To refund them, add a [Manage Points](/actions/sub-actions#manage-points) step to the action's **Catch SubActions**, which run for [some failures](/actions/#when-something-goes-wrong).
- Everyone pays, including you and your moderators.
- Commands run by an action, a Stream Deck or a script are free.

Keywords can cost points too, but stay silent if someone doesn't have enough.

### Who can use it

| Minimum Rank | Lets in |
|---|---|
| Viewer, Regular | Everyone |
| Follower | Followers |
| Subscriber | Subscribers, VIPs, moderators, you |
| Vip | VIPs, moderators, you |
| Moderator | Moderators, you |
| Streamer | You and the bot |

**Specific Ranks Allowed** looks at a person's highest rank only. Choosing just Subscriber leaves out a subscriber who is also a moderator.

**Allowed users** narrows the list further. People on it still need the minimum rank.

## Keywords

A keyword starts an action when it appears in a message. Add a **Chat Keyword** trigger to an action, click **Create New**, click **Create**, then **Add Trigger**. Or make one first under **Commands → Keywords → New Keyword**. The **Keyword reaction** recipe does the second part for you.

| Setting | What it does |
|---|---|
| Keyword/Pattern | The text to look for |
| Is Regex | Treats it as a pattern instead of plain text |
| Case Sensitive | Capital letters must match |
| Test Message | Try a message here before you save |

It also has the cooldowns and ranks above. Set a global cooldown, or a popular word will flood your chat.

Plain text matches **anywhere** in a message, so `gg` also matches "bi**gg**er". Use a pattern to be exact:

| To match | Pattern, with **Is Regex** on |
|---|---|
| `gg` as a whole word | `\bgg\b` |
| Only `gg` and nothing else | `^gg$` |
| A message starting with `hello` | `^hello` |
| Any of several words | `\b(hi\|hello\|hey)\b` |

Messages that start with `!` are ignored. If a message matches more than one keyword, only the first one runs.

## Default commands

The bot comes with commands for points, games, music, giveaways, shoutouts, quotes and more. See them all under **Commands → Default Commands**, or [in this list](/reference/commands).

Click **Edit** to change a command's cooldown, rank or name. **Custom Command Trigger** is the new name: change `getpoints` to `points` and viewers type `!points`. The old name stops working, so add an alias if you want both.

You can't change what a default command does. To add something to it, use its [trigger](/actions/triggers), if it has one, or turn it off and make your own.

## Aliases

An alias is a second name. In **Commands → Aliases**, enter the new name and the command it stands for, both without `!`.

Anything typed after the alias is passed on: with `p` for `getpoints`, `!p ninja` works like `!getpoints ninja`. Ranks and cooldowns come from the real command.

Aliases need the **Alias** feature turned on under **Configuration → Bot Settings**.

## Audio commands

The quick way to give a sound its own command.

1. Upload the sound under **Configuration → Tools → Media Library**.
2. In **Commands → Audio Commands**, click **New Audio Command**, name it and choose the sound.

It plays through your [overlay](/guides/alerts). To do anything more, such as showing a picture, make an action with **Play Sound** instead.

From chat, you can use `!disableaudiocommand name` and `!enableaudiocommand name` to turn one off and on, and `!refreshaudiocommands` to reload them.

## External commands

If you also run another bot, list its commands here so your viewers see everything on one page. This bot **doesn't answer them**. The cooldown and rank are only for show.

## Your public commands page

Viewers can see your commands on the bot's **Commands** page, if you've [made the bot reachable](/running/network). Disabled commands and those with **Exclude from UI** on aren't listed.

## A command doesn't work

1. Open **Actions → History**. If the action is there, the command worked and a step went wrong.
2. If it isn't there, check that the command isn't **Disabled**, that your rank is high enough, and that it isn't cooling down.
3. Check the action is **Enabled**, and that **Online Only** is off if you're testing offline.
4. Check the action has a **Chat Command** trigger for this command.

If no command works at all, see [The bot talks but doesn't answer commands](/help/troubleshooting#the-bot-talks-but-doesn-t-answer-commands).
