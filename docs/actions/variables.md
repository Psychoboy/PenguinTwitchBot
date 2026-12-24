# Variables

A variable is a placeholder such as `%user%` that the bot fills in when an [action](/actions/) runs.

`Welcome, %user%!` becomes `Welcome, Ninja!`

- Write the name between two `%` signs. Capital letters don't matter.
- They work in nearly every text setting: messages, alerts, OBS names, amounts. The exceptions are noted on each [step](/actions/sub-actions).
- **Available Variables,** in the action editor, lists what you can use at each point. Click one to copy it.
- A variable the bot doesn't know is left as typed. Seeing `%target%` in chat means the trigger doesn't provide it, or the name is misspelled.

Game chat templates, on each game's settings page, are different: they use `{Name}`.

## Always available

These work in every action.

| Variable | Becomes |
|---|---|
| `%user%` | Whoever started the action. If nobody did, your channel name |
| `%streamer%` | Your channel name |
| `%bot%` | The bot's name |
| `%date%` | Today's date, as your computer writes it |
| `%time%` | The time, with seconds |
| `%random%` | A random number from 1 to 100 |
| `%random(1, 20)%` | A random number between two you choose, including both. They can be negative |

Each `%random%` is picked separately, so two in one message are usually different. To use the same number twice, add a [Random Number](/actions/sub-actions#random-number) step.

## From a command or keyword

For someone typing `!hug @Ninja so much`:

| Variable | Becomes |
|---|---|
| `%user%` or `%displayname%` | The viewer's display name |
| `%name%` | Their login name, in lower case |
| `%userid%` | Their Twitch ID, which never changes |
| `%command%` | `hug` |
| `%args%` or `%rawinput%` | `@Ninja so much`: everything after the command |
| `%args_0%`, `%args_1%`… | `@Ninja`, `so`, `much`: one word each, counting from 0 |
| `%target%` | `Ninja`: the first word, without `@`. Empty if they typed nothing |
| `%targetorself%` | The same, or the viewer's own name if they typed nothing |
| `%issub%`, `%isvip%`, `%ismod%`, `%isbroadcaster%` | `True` or `False` |
| `%issuborhigher%`, `%isviporhigher%`, `%ismodorhigher%` | `True` if they have that rank or a higher one |
| `%color%`, `%resolvedcolor%` | Their name color. The second is white if they haven't set one |
| `%emoteurl%` | A picture of the emote they used |
| `%fromownchannel%` | `True` if typed in your chat, `False` if it came from another channel in a shared chat |

`%args_1%` doesn't exist if they typed only one word, so it stays as typed. Check for it with an [If/Else](/actions/examples#check-what-they-typed).

For a **keyword**, `%args%` is the whole message, since there's no command in front.

## From other triggers

| Trigger | Variables |
|---|---|
| Follows, subs, cheers, raids, rewards, ads, going live | [Twitch events](/actions/triggers#twitch-events) |
| Watch streaks, announcements, charity | [Chat Notification](/actions/triggers#chat-notification) |
| Timers, banned songs, credits, deaths | [Triggers](/actions/triggers#timers-and-schedules) |
| Games, gambling and fishing | [Game and fishing triggers](/actions/game-triggers) |
| A Stream Deck or script | [Whatever you put in the address](/guides/stream-deck#send-extra-information) |

## From earlier steps

A step can create variables for the steps **below** it:

| Step | Creates |
|---|---|
| [Counter](/actions/sub-actions#counter) | `%counter_value%`, `%counter_NAME%`, `%counter_old_value%`, `%counter_display_name%` |
| [Random Number](/actions/sub-actions#random-number) | `%random_int%` |
| [Check Points](/actions/sub-actions#check-points) | `%TargetPoints%`, `%TargetPointsFormatted%` |
| [Manage Points](/actions/sub-actions#manage-points) | `%ManagePointsAmount%` |
| [Follow Age](/actions/sub-actions#follow-age) | `%followage%`, `%followage_date%` |
| [Watch Time](/actions/sub-actions#watch-time) | `%watch_time%` |
| [Stream Uptime](/actions/sub-actions#stream-uptime) | `%uptime%` |
| [Current Time](/actions/sub-actions#current-time) | `%current_time%` |
| [Giveaway Prize](/actions/sub-actions#giveaway-prize) | `%prize%` |
| [Select Random Viewers](/actions/sub-actions#select-random-viewers) | `%selected_viewer_1%`…, `%selected_viewer_count%` |
| [OpenAI Prompt](/actions/sub-actions#openai-prompt) | `%AiResponse%` |
| [External API](/actions/sub-actions#external-api) | `%ExternalApiResponse%` |
| [Set Variable](/actions/sub-actions#set-variable) | Any name you like |
| Catch steps | `%ActionErrorMessage%` |

### Raffles

| Variable | Contents |
|---|---|
| `%raffle_name%`, `%raffle_key%`, `%raffle_join_command%` | What you set in **Raffle Start** |
| `%raffle_success%`, `%raffle_status%` | Whether the step worked, and why not |
| `%raffle_is_active%`, `%raffle_has_entries%`, `%raffle_entry_count%` | How it's going |
| `%raffle_username%`, `%raffle_joined%`, `%raffle_already_entered%` | After **Raffle Enter:** who, and whether they got in |
| `%raffle_total_award%`, `%raffle_winner_count%` | The prize, and how many can win |
| `%raffle_winners%`, `%raffle_winner_1%`…, `%raffle_resolved_winner_count%` | After **Raffle End:** who won |
| `%raffle_each_award%`, `%raffle_awarded_total%` | After **Raffle End:** what they got |

### Fishing step

The **Fishing** step gives you the [catch variables](/actions/game-triggers#fishing) for the last catch, plus totals for all its casts: `%fish_summary%`, `%fish_catch_count%`, `%fish_extra_catch_count%`, `%fish_accident_count%`, `%fish_total_gold%`, `%fish_total_weight%`, `%fish_total_points_awarded%`, `%fish_best_name%`, `%fish_best_rarity%`, `%fish_best_stars%` and `%fish_best_gold%`.

## Sums

Put a sum between `$math(` and `)$`. The `$` at the end is needed.

| You write | For example |
|---|---|
| `$math(%counter_deaths% + 1)$` | `13` |
| `$math(%bits% * 2)$` | `200` |
| `$math(round(%viewers% / 3, 0))$` | `4` |
| `$math(min(%args_0%, 100))$` | No more than 100 |

Variables are filled in first. If the result is `NaN`, something in the sum isn't a number: often a viewer typed a word, or the value has a thousands separator, such as `1,500`. Use the plain version, like `%TargetPoints%` instead of `%TargetPointsFormatted%`.

## Global variables

Ordinary variables disappear when the action ends. A **global variable** is kept until you change it, even after a restart.

Use one to remember something between actions: today's challenge, the current champion, whether a game is on.

1. Save it with a [Set Global Variable](/actions/sub-actions#set-global-variable) step.
2. In another action, load it with [Get Global Variable](/actions/sub-actions#get-global-variable), which copies it into an ordinary variable you name.
3. Use that variable in the steps below.

::: warning Load it first
`%champion%` doesn't work just because there's a global variable called `champion`. It needs the **Get Global Variable** step.
:::

See and edit them all under **Actions → Global Variables**. For numbers that go up and down, use a [counter](/actions/counters).
