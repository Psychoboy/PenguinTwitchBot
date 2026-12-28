# Counters

A counter is a number the bot remembers: deaths, wins, how many times you've said "literally".

For deaths there's already `!death`, which keeps a separate count for each game. Make a counter for anything else.

## Make one

1. In **Actions → Counters**, click **New Counter**.
2. Give it a name without spaces, such as `wins`.
3. Turn on **Create chat command, action & subactions**, and choose the command's name and reply.
4. Click **Save**.

Now type `!wins +` in chat.

## Use it from chat

| You type | What happens |
|---|---|
| `!wins` | Shows the number |
| `!wins +` | Adds one step. Also `++`, `add` or `inc` |
| `!wins -` | Takes one step away. Also `--`, `sub` or `dec` |
| `!wins +5`, `!wins -3` | Adds 5, takes away 3 |
| `!wins 42` or `!wins set 42` | Sets it to 42 |
| `!wins reset` | Back to the initial value |

Everyone can look. Who can change it is up to you, with the ranks below. Follower isn't checked, so it lets everyone in.

## Settings

| Setting | Default | What it does |
|---|---|---|
| Counter Name | | Used in commands and variables. Keep it short, with no spaces |
| Display Name | | The name viewers see, such as `Boss wins` |
| Current Value | 0 | The number now |
| Initial Value | 0 | Where **reset** takes it |
| Step | 1 | How much `+` and `-` change it by |
| Minimum, Maximum | None | It never goes past these |
| Increment, Decrement, Set | Moderator | The lowest rank that can do each |
| Reset | Streamer | The lowest rank that can reset it |

## Show it on stream

**On your overlay:** in **Overlays & OBS → Overlay Editor**, click **Add Widget → Counter** and choose the counter. You can show several in one widget, with your own labels, colors and fonts. It updates by itself.

**As its own browser source:** add `http://localhost:5000/counter.html?counters=wins` to OBS. List more with commas, and style it with the settings below.

| Add to the address | Example |
|---|---|
| `counters` | `counters=wins,losses` |
| `fontFamily`, `fontSize` | `fontSize=32px` |
| `color`, `labelColor` | `color=%23ffffff` (`%23` stands for `#`) |
| `bgColor`, `itemBgColor` | `bgColor=transparent` |
| `layout` | `layout=row` or `layout=column` |
| `align`, `gap`, `padding` | `align=center&gap=16px` |

**As a text file:** the bot also writes each counter to `Data/counters` in its program folder, as `wins.txt` (the number) and `wins-full.txt` (`Boss wins: 12`). An OBS text source can read either.

## Use it in an action

The [Counter](/actions/sub-actions#counter) step changes or reads a counter, and creates these for the steps below it:

| Variable | Contents |
|---|---|
| `%counter_value%` | The number now |
| `%counter_old_value%` | The number before |
| `%counter_wins%` | The same as `%counter_value%`, under the counter's own name. Useful when an action uses two counters |
| `%counter_display_name%` | The display name |
| `%counter_success%` | `False` if the viewer wasn't allowed to change it |

To show a counter in an unrelated message, add a Counter step set to **Get / Read Value Only** first.

::: tip Ranks still apply
When a **command** starts the action, the viewer needs the counter's rank for that change. For a `!fail` command that anyone can use to add one, set the counter's **Increment** rank to Viewer. Follows, rewards, timers and other triggers aren't checked.
:::

::: warning Stuck at 100?
Counter steps added by hand in v0.5.0 or earlier have their own minimum of 0 and maximum of 100, which replace the counter's limits. Open the step and clear both boxes.
:::

### Ideas

- A **channel point reward** that adds one to a "hydrate" counter.
- An **If/Else** that plays a sound when `%counter_value%` reaches 100.
- A **Stream Deck button** that adds a death. See [Stream Deck and scripts](/guides/stream-deck).
- A **Stream Online** trigger that resets a daily counter.
