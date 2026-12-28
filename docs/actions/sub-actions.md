# Steps (sub-actions)

Every step you can add to an [action](/actions/), and what each setting does. In **Actions → Manage Actions**, open an action and click **Add SubAction**.

- Text settings take [variables](/actions/variables) unless noted, and sums such as `$math(%args_0% * 2)$`.
- Every step also has an **Enabled** switch, so you can turn one off without deleting it.
- A step is skipped if its feature is turned off under **Settings → Bot Settings**.
- **Gives you** lists the variables a step creates for the steps after it.

Steps for the minigames and fishing are on [their own page](/actions/game-sub-actions).

## Chat, sound and alerts

### Alert

Shows text, an image or a video on the **Alerts** widget of your [overlay](/guides/alerts), with an optional sound.

| Setting | Default | Notes |
|---|---|---|
| Alert Text |  |  |
| Image/Video File |  | Path to media file |
| Audio File |  | Optional explicit media library audio file |
| Duration (seconds) | `3` | 1 to 60 |
| Volume | `0.8` | 0 to 1 |
| Custom CSS |  |  |
| Alert channel |  | Optional channel name to route this alert to a specific overlay; leave blank for default |

Upload files first under **Overlays & OBS → Media Library**, up to its **Max Upload Size**. Leave **Alert channel** empty unless you have more than one Alerts widget and want to choose which one shows it.

### Fireworks

Launches fireworks on the overlay. Your layout needs the **Fireworks** widget.

| Setting | Default | Notes |
|---|---|---|
| Burst Count | `1` | Number of bursts (1-100). Supports `%variables%` and `$math(expression)$`; for example, `$math(%Amount% + 1)$`. |
| Delay Before First Burst (ms) | `0` | Pause before this sub-action's first burst (0-60000). Supports `%variables%` and `$math(expression)$`; useful between show phases. |
| Delay Between Bursts (ms) | `100` | Delay between bursts in milliseconds (0-60000). Supports `%variables%` and `$math(expression)$`. |
| Delay Variance (±ms) | `0` | Randomly varies each between-burst delay by up to this amount (0-60000). Supports `%variables%` and `$math(expression)$`; negative results are clamped to 0. |
| Shell Override |  | Leave blank to use the Fireworks widget setting. Supports `%variables%`. |
| Size Override |  | Leave blank to use the Fireworks widget setting. Use 0-5; supports `%variables%`. |

For a show with several phases, add more than one Fireworks step and use **Delay Before First Burst** to space them. More than 100 bursts also needs several steps.

### Emote Effect

Plays an effect on the overlay, such as rain, explode or spelled text. Your layout needs the **Emote Effects** widget. See [Emote effects](/features/emote-effects).

| Setting | Default | Notes |
|---|---|---|
| Effect | Rain | Count, duration, size and spin default to this effect's settings on the Emote Effects page |
| Emotes |  | Pick one or more emotes or images. `%Emote%` or `%Args%` uses the ones from the trigger. Empty uses the fallback emotes |
| Text (Spell Text only) |  | The word to draw, such as `HYPE` or `%User%` |
| Count |  | 1-500. Supports `%variables%` and `$math(expression)$`, such as `$math(%Amount% / 10)$` |
| Duration in ms |  | 500-60000 |
| Size in px |  | 8-1080 |
| Spin |  | Off, Slow, Fast or Random |
| Ignore Limits | Off | Skips **Emotes per second** and **Max emotes per effect**. The widget's **Max on screen** still applies |

### Play Sound

Plays a sound from your media library through the overlay.

| Setting | Default | Notes |
|---|---|---|
| Sound File | Required | Upload sounds under **Overlays & OBS → Media Library**. |

### Reply to Message

Replies to the chat message that started the action. If there was no message, for example on a timer or a raid, it sends a normal message.

| Setting | Default | Notes |
|---|---|---|
| Message | Required | The text to send. Takes [variables](/actions/variables). |
| Use Bot Account | On | When there is no chat message to reply to, send as the bot account instead of the broadcaster. Replies always come from the bot. |
| Fall Back to Broadcaster | On | If the bot cannot send the reply (not connected, or Twitch drops the message), send it as the broadcaster instead, mentioning the viewer. |
| This Channel Only (Shared Chat) | On | During a Shared Chat session, show bot messages only in this channel instead of every channel in the session. |

### Send Message

Sends a chat message.

| Setting | Default | Notes |
|---|---|---|
| Message | Required | The text to send. Takes [variables](/actions/variables). |
| Use Bot Account | On | Send as the bot account. When off, the message is sent as the broadcaster. |
| Fall Back to Broadcaster | On | If the bot account cannot send (not connected, or Twitch drops the message), send it as the broadcaster instead. |
| This Channel Only (Shared Chat) | On | During a Shared Chat session, show bot messages only in this channel instead of every channel in the session. |

To reply to the person's own message instead, use [Reply to Message](#reply-to-message).

### TTS

Reads a message aloud through the overlay.

| Setting | Default | Notes |
|---|---|---|
| Username to get voice from |  | Uses this viewer's chosen voice, or a voice you saved under this name. If there is none, a random voice. |
| Message | Required | The message that will be spoken by the TTS system. Supports variables like `%user%`, `%target%`, `%message%`. |

If the text-to-speech filter blocks the message, it is not read out, and the action runs the [Catch steps](/actions/#when-something-goes-wrong).

## Logic and control

### Break

Stops the action here. Put it in an If/Else branch to stop early. It stops only this action, not the one that started it, and does nothing in a **Concurrent** action.

### Delay

Waits before the next step.

| Setting | Default | Notes |
|---|---|---|
| Duration (milliseconds) | `10` | You can enter a `%variable%` or a number. The value is in milliseconds. |

1000 is one second. If the value isn't a number, there is no delay.

### Execute Action

Starts another action. This one carries on without waiting for it.

| Setting | Default | Notes |
|---|---|---|
| Action to Execute | Required |  |
| Action Parameters |  | Optional parameters to pass to the action. Separate multiple parameters with spaces. Can use variables like `%user%`. |
| Run with Elevated Rank | Off | If enabled, the action will run with elevated rank. Use with caution. |
| Rank Level to Run At |  | If elevated rank is enabled, execute the action at the selected level. |

The other action gets a copy of this action's variables. Nothing it changes comes back. **Action Parameters** become its `%args%`, `%target%` and so on, as if typed after a command.

### Execute Command

Runs one of your action commands, as if the viewer who started the action had typed it. If no viewer started it, it runs as you.

| Setting | Default | Notes |
|---|---|---|
| Command | Required |  |
| Command Parameters |  | Optional parameters to pass to the command. Separate multiple parameters with spaces. Can use variables like `%user%`. |
| Run with Elevated Rank | Off | If enabled, the command will run with elevated rank, allowing it to bypass user level requirements. Use with caution. |
| Rank Level to Run At |  | If elevated rank is enabled, execute the command at the selected level. |

To run a command the viewer isn't allowed to use, turn on **Run with Elevated Rank** and choose the rank.

### Execute Default Command

Runs one of the built-in commands, as if the viewer who started the action had typed it. If no viewer started it, it runs as you.

| Setting | Default | Notes |
|---|---|---|
| Command | Required |  |
| Command Parameters |  | Optional parameters to pass to the command. Separate multiple parameters with spaces. Can use variables like `%user%`. |
| Run with Elevated Rank | Off | If enabled, the command will run with elevated rank, allowing it to bypass cooldowns and user level requirements. Use with caution. |
| Rank Level to Run At |  | If elevated rank is enabled, execute the command at the selected level. |

To run a command the viewer isn't allowed to use, turn on **Run with Elevated Rank** and choose the rank.

### Logic: If/Else

Compares two values and runs one of two lists of steps.

| Setting | Default | Notes |
|---|---|---|
| First Value | Required | The first value to compare (supports variables) |
| Comparison Operator | Equals | **Choices:** Equals, NotEquals, GreaterThan, GreaterThanOrEqual, LessThan, LessThanOrEqual, Contains, NotContains, StartsWith, EndsWith |
| Second Value | Required | The second value to compare (supports variables) |

Save the step first, then open it to fill in the **If True** and **If False** lists. You can put one If/Else inside another.

- Text comparisons ignore upper and lower case.
- The greater-than and less-than operators need a number on both sides. If either isn't a number, the result is false.
- To check a rank, compare `%ismodorhigher%`, `%isviporhigher%` or `%issuborhigher%` with `True`.
- A variable that doesn't exist stays as typed, so `%target%` from a timer is the text `%target%`, not empty.

### Reset Cooldowns

Clears a command's cooldown. Use it when a command turned out not to do anything, so the viewer can try again straight away.

| Setting | Default | Notes |
|---|---|---|
| Command | `%CooldownCommandName%` | Choose a command or keyword. Defaults to the current action trigger command. Use `%CooldownCommandName%` if you want to keep it dynamic. |
| User | `%CooldownUserName%` | Defaults to the triggering user. Use `%CooldownUserName%` if you want to keep it dynamic. |
| Reset User Cooldown | On |  |
| Reset Global Cooldown | On |  |

### Toggle Command Disabled

Turns one of your commands off or on. It sets the state you choose; it doesn't flip it.

| Setting | Default | Notes |
|---|---|---|
| Command | Required |  |
| Disable Command | Off |  |

For two-way control, make two commands, or use the **Command group toggle** recipe.

### Toggle Timer Group Enabled

Turns a [timer group](/actions/timers) on or off. Turning it on restarts its countdown.

| Setting | Default | Notes |
|---|---|---|
| Timer Group | Required |  |
| Enable Timer Group | On |  |

## Variables, counters and files

### Counter

Changes or reads a [counter](/actions/counters).

| Setting | Default | Notes |
|---|---|---|
| Counter Name | Required | Choose one, or type its name |
| Operation | Evaluate from Command Arguments | **Choices:** Evaluate from Command Arguments (+, -, reset, set), Increment (+), Decrement (-), Reset, Set to Value, Get / Read Value Only |
| Value / Amount |  | Optional amount to add/subtract or set to. If blank, uses counter's default step. |
| Destination Variable |  | Optional custom variable name (without % signs) to save the resulting count into. |
| Minimum Value (Override) |  | Leave empty to use the counter's own limit |
| Maximum Value (Override) |  | Leave empty to use the counter's own limit |

::: warning Steps made in v0.5.0 or earlier
These started with a minimum of 0 and a maximum of 100, which replace the counter's own limits. If your counter sticks at 100, open the step and clear both boxes.
:::

**Gives you:** `%counter_value%`, `%counter_NAME%`, `%counter_old_value%`, `%counter_name%`, `%counter_display_name%`, `%counter_operation%` and `%counter_success%`.

### Current Time

Gets the time on the bot's computer.

**Gives you:** `%current_time%`, such as `8:15:30 PM`. `%time%` and `%date%` work [without a step](/actions/variables#always-available).

### External API

Calls a web address and stores the reply.

| Setting | Default | Notes |
|---|---|---|
| URL | Required | The address to call. Can contain variables |
| HTTP Method | GET | **Choices:** GET, POST, PUT, DELETE, PATCH |
| Headers | `Accept: text/plain` | One header per line (e.g., Accept: text/plain) |

**Gives you:** `%ExternalApiResponse%`, the whole reply as text.

Variables work in the URL and the headers. In the URL, spaces and symbols in a variable are made safe for you, so `https://example.com/search?q=%args%` works whatever the viewer types. A variable at the very start is used as it is, so it can hold the first part of the address.

::: warning No request body
It can't post to services that need one, such as a Discord webhook.
:::

### Get Global Variable

Copies a [global variable](/actions/variables#global-variables) into this action.

| Setting | Default | Notes |
|---|---|---|
| Global Variable Name | Required | Use the global variable name directly, without % signs. |
| Local Variable Name | Required | The value will be copied into this action variable. |

If there's no global variable with that name, you get empty text.

### Random Number

Picks a random whole number. Both ends are included.

| Setting | Default | Notes |
|---|---|---|
| Minimum Value | `0` |  |
| Maximum Value | `100` |  |

**Gives you:** `%random_int%`, which stays the same for the rest of the action. Use this instead of `%random(1, 100)%` when you need the number twice.

### Set Global Variable

Saves a value that outlives the action and restarts.

| Setting | Default | Notes |
|---|---|---|
| Global Variable Name | Required | Use the variable name directly, without % signs. Max 255 characters after trimming. |
| Value | Required | Use `%localVariable%` to pull from the current action variables. |

### Set Variable

Sets a variable for the rest of this action.

| Setting | Default | Notes |
|---|---|---|
| Variable Name | Required | The name of the variable to set. This is how you will reference the variable in other actions. |
| Value | Required | The value to set the variable to. This can be a string, number, or boolean. |

Type the name without `%`. To keep a value after the action ends, use [Set Global Variable](#set-global-variable).

### Write File

Writes text to a file on the bot's computer. OBS can show a text file, so this also works for a "latest follower" label.

| Setting | Default | Notes |
|---|---|---|
| File Path | Required | The full path. Variables don't work here. |
| Content | Required |  |
| Append to File | On | On adds to the end. Off replaces the file. |

Each write starts with a new line.

## Points and channel points

### Check Points

Looks up how many points a viewer has.

| Setting | Default | Notes |
|---|---|---|
| Point Type | Required |  |
| Target User | `%TargetUser%` | Use `%user%` for the viewer who ran the command, or `%target%` for someone they named. |

**Gives you:** `%TargetPoints%` (plain number, for comparing) and `%TargetPointsFormatted%` (with separators, for chat).

If the viewer isn't found, the Catch steps run.

### Gift Points

Moves points from one viewer to another.

| Setting | Default | Notes |
|---|---|---|
| Point Name | Required | The type of points to gift. |
| From Username | `%user%` | Who the points are gifted from. You can use variables like `%user%`. |
| Target Username | `%target%` | Who the user is gifting to. You can use variables like `%target%`. |
| Amount | `%Args_1%` | The amount of points to gift. You can use variables like `%Args_1%`. |

Fails, and runs the Catch steps, if the amount isn't valid, the viewer isn't found, they chose themselves, or they don't have enough.

### Manage Points

Adds, removes or sets points for one viewer, or gives points to everyone active.

| Setting | Default | Notes |
|---|---|---|
| Point Type | Required |  |
| Operation | Add |  |
| Target User | `%User%` | Used for Add, Remove, and Set. Defaults to the triggering user; AddActive ignores this field. |
| Amount / Formula | `%Score%` | Change this unless a game started the action. `%Score%` only exists there. Takes `$math(...)$`. |

| Operation | What it does |
|---|---|
| Add | Gives the viewer points |
| Remove | Takes points. If they don't have enough, nothing is taken and the Catch steps run |
| Set | Sets their balance to exactly this |
| AddActive | Gives the amount to every active viewer |

Amounts are rounded to whole numbers. **Gives you:** `%ManagePointsAmount%`.

To charge for a command, its [Point Cost](/actions/commands#point-cost) is simpler. Use **Remove** for [your own message or a price that changes](/actions/examples#charge-points-for-a-command).

### Point Command

Runs a points command, such as adding points, as if the viewer who started the action had typed it. If no viewer started it, it runs as you.

| Setting | Default | Notes |
|---|---|---|
| Point Command Name | Required |  |
| Command Arguments |  | Optional arguments to pass to the command. Separate multiple arguments with spaces. Typical usage is `%user%` AMOUNT. |
| Respond in Chat | On | If enabled, the bot will respond in chat with the result of the command execution. |
| Run with Elevated Rank | Off | If enabled, the command will run with elevated rank, allowing it to bypass cooldowns and user level requirements. Use with caution. |
| Rank Level to Run At |  | If elevated rank is enabled, execute the command at the selected level. |

**Gives you:** only with **Respond in Chat** off, `%TotalPoints%` (the balance afterwards) for commands that add, get or set points, and `%AmountAdded%` for commands that add them.

To run a command the viewer isn't allowed to use, turn on **Run with Elevated Rank** and choose the rank.

### Set Channel Point Enabled State

Adds or removes a channel point reward from your channel's list.

| Setting | Default | Notes |
|---|---|---|
| Reward Name | Required |  |
| Enable Reward | On |  |

Twitch only lets the bot change rewards that the bot created.

### Set Channel Point Paused State

Pauses or unpauses a reward. A paused reward is still listed, but can't be redeemed.

| Setting | Default | Notes |
|---|---|---|
| Reward Name | Required | The reward's exact title |
| Pause Reward | Off | On pauses it, off unpauses it |

Twitch only lets the bot change rewards that the bot created.

## Viewers

### Follow Age

Looks up how long someone has followed you.

| Setting | Default | Notes |
|---|---|---|
| Target User | `%targetorself%` | Use variables like `%user%`, `%target%`, `%targetorself%` |

**Gives you:** `%followage%` (a full sentence, ready to send) and `%followage_date%`.

### For Each Viewer

Runs another action once for each viewer in a group.

| Setting | Default | Notes |
|---|---|---|
| Action to Run | Required | The action to run for each viewer. The `%user%` variable will be set to each viewer's username. |
| Viewer Group | AllViewers | **AllViewers:** everyone in chat. **ActiveViewers:** anyone active in the last 15 minutes, plus lurkers from the last hour. **Subscribers:** subscribers in chat. |

That action only gets `%user%`, set to the viewer's name. Known bots are skipped. In a busy chat this is a lot of runs, so don't send a chat message in each.

### Giveaway Prize

Looks up the prize set for the [giveaway](/guides/raffles).

| Setting | Default | Notes |
|---|---|---|
| Prize Variable |  | The prize will be available as `%prize%` variable |

**Gives you:** `%prize%`.

### Select Random Viewers

Picks viewers at random from chat, never the same one twice.

| Setting | Default | Notes |
|---|---|---|
| Number of Viewers | `1` | If fewer eligible viewers are available, all available viewers are selected. 1 to 100 |
| Active Viewers Only | Off | When enabled, only viewers who have interacted recently will be selected. |
| Excluded Viewers |  | Optional. Enter usernames or variables such as `%user%`, separated by commas or new lines. |

**Gives you:** `%selected_viewer_1%`, `%selected_viewer_2%` and so on, and `%selected_viewer_count%`. If chat is empty the count is 0, so check it with an If/Else.

### Stream Uptime

Looks up how long you've been live.

**Gives you:** `%uptime%` as hours, minutes and seconds, or `Offline`.

### Watch Time

Looks up how long someone has watched.

| Setting | Default | Notes |
|---|---|---|
| Target User | `%targetorself%` | Use variables like `%user%`, `%target%`, `%targetorself%` |

**Gives you:** `%watch_time%`.

## OBS

These need an [OBS connection](/guides/alerts#let-the-bot-control-obs). Names must match OBS exactly, and can contain variables. If OBS isn't connected, the step fails and the action stops.

### OBS - Set Browser Source URL

Change the URL of a browser source in OBS.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Browser Source Name | Required | Name of the OBS browser source |
| URL | Required | URL to load in the browser source |

### OBS - Set Color Source Color

Change the color of a color source in OBS.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Color Source Name | Required | Name of the OBS color source |
| Color | `#FFFFFF` | Hex color (#RRGGBB or #AARRGGBB) |

### OBS - Set Image Source File

Change the image file displayed by an image source in OBS.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Image Source Name | Required | Name of the OBS image source |
| File Path | Required | Absolute image file path |

### OBS - Set Media Source File

Change the file or URL played by a media source in OBS.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Media Source Name | Required | Name of the OBS media source |
| File Path or URL | Required | Media file path or URL |

### OBS - Set Media State

Plays, pauses, stops or restarts a media source.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Media Source Name | Required | Name of the OBS media source |
| Action | Play | Media action to trigger **Choices:** Play, Pause, Stop, Restart, Next, Previous |

### OBS - Set Scene

Change the current scene in OBS.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Scene Name | Required | Scene to switch to |

### OBS - Set Scene Filter State

Enable or disable a filter on an OBS scene.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Scene Name | Required | Scene that has the filter |
| Filter Name | Required | Filter to toggle on the scene |
| Filter Enabled | On |  |

### OBS - Set Source Audio Track State

Enable or disable an audio mix track for a source in OBS.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Source Name | Required | Audio source name |
| Track Number | `1` | Audio track from 1 to 6. 1 to 6 |
| Track Enabled | On |  |

### OBS - Set Source Filter State

Enable or disable a filter on any OBS source (input or scene).

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Source Name | Required | Source that has the filter |
| Filter Name | Required | Filter to enable or disable |
| Filter Enabled | On |  |

### OBS - Set Source Mute State

Mute or unmute a source in OBS.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Input Name | Required | Input to mute or unmute |
| Muted | Off |  |

### OBS - Set Source Visibility

Show or hide a source in a scene.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Scene Name | Required | Scene containing the source |
| Source Name | Required | Source to show or hide |
| Visible | On |  |

### OBS - Set Text

Changes the words in a text source.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Text Source Name | Required | Name of the OBS text source |
| Text Content | Required | Text to show in OBS |

### OBS - Trigger Hotkey

Presses an OBS hotkey. Set the same key in OBS under **Settings → Hotkeys**.

| Setting | Default | Notes |
|---|---|---|
| OBS Connection | Required | Which [OBS connection](/guides/alerts#let-the-bot-control-obs) to use |
| Hotkey | Required | Select the OBS hotkey to trigger |

## Stream timer

These control the **Timer** widget on your overlay. Most streams only need one timer, called `Default`. An action can run when a timer reaches zero, with the [Stream Timer Reached Zero](/actions/triggers#timers-and-schedules) trigger.

### Overlay Timer - Add Time

Adds time to the on-stream timer overlay.

| Setting | Default | Notes |
|---|---|---|
| Timer | `Default` | Name of the timer to target. Supports `%variables%`. Leave empty for 'Default'. |
| Time to add | `60` | Seconds or hh:mm:ss. Supports `%variables%`. |

### Overlay Timer - Remove Time

Removes time from the on-stream timer overlay.

| Setting | Default | Notes |
|---|---|---|
| Timer | `Default` | Name of the timer to target. Supports `%variables%`. Leave empty for 'Default'. |
| Time to remove | `60` | Seconds or hh:mm:ss. Supports `%variables%`. The timer never goes below zero. |

### Overlay Timer - Show/Hide

Shows, hides or toggles the visibility of an on-stream timer overlay.

| Setting | Default | Notes |
|---|---|---|
| Timer | `Default` | Name of the timer to target. Supports `%variables%`. Leave empty for 'Default'. |
| Visibility | Hide | **Choices:** Show, Hide, Toggle |

### Overlay Timer - Start

Starts the on-stream timer overlay, optionally setting the direction and starting value.

| Setting | Default | Notes |
|---|---|---|
| Timer | `Default` | Name of the timer to target. Supports `%variables%`. Leave empty for 'Default'. |
| Direction | Count up | **Choices:** Count up, Count down |
| Start time |  | Seconds or hh:mm:ss. Supports `%variables%`. Leave empty to resume from the current value. |
| Reset to zero on start | Off |  |

### Overlay Timer - Stop

Stops the on-stream timer overlay, optionally resetting it back to zero.

| Setting | Default | Notes |
|---|---|---|
| Timer | `Default` | Name of the timer to target. Supports `%variables%`. Leave empty for 'Default'. |
| Reset to zero on stop | Off |  |

## Raffles

A raffle's steps find each other by **Raffle Key**, so use the same key in all of them.

### Raffle End

Close a raffle, pick winners, and award the configured total.

| Setting | Default | Notes |
|---|---|---|
| Raffle Key | Required | Must match the Raffle Key set in the Raffle Start sub-action. |

### Raffle Enter

Add the current command user to a running raffle.

| Setting | Default | Notes |
|---|---|---|
| Raffle Key | Required | Must match the Raffle Key set in the Raffle Start sub-action. |

### Raffle Get Entry Count

Load the current number of entries for a running raffle into variables.

| Setting | Default | Notes |
|---|---|---|
| Raffle Key | Required | Must match the Raffle Key set in the Raffle Start sub-action. |

### Raffle Set Total Award

Update the total award for a running raffle.

| Setting | Default | Notes |
|---|---|---|
| Raffle Key | Required | Must match the Raffle Key set in the Raffle Start sub-action. |
| Total Award | `0` | You can enter a number or a `%variable%`. |

### Raffle Set Winner Count

Update the winner count for a running raffle.

| Setting | Default | Notes |
|---|---|---|
| Raffle Key | Required | Must match the Raffle Key set in the Raffle Start sub-action. |
| Winner Count | `1` | At least 1 |

### Raffle Start

Opens a raffle.

| Setting | Default | Notes |
|---|---|---|
| Raffle Key | Required | Unique key used by start, enter, end, and query subactions. |
| Raffle Name |  | Display name written to variables for messages. |
| Join Command |  | Optional command name written to variables for announcements. |
| Point Game | `raffle` | Choose one or type a new name. Point game that winners will be awarded when the raffle ends. |
| Point Type Override |  | Optional point type to use for this raffle. Empty keeps the point-game mapping. |
| Winner Count | `1` | At least 1 |
| Total Award | `0` | You can enter a number or a `%variable%`. |

Every raffle step fills in [raffle variables](/actions/variables#raffles). The **Timed raffle** recipe builds all of these for you.

## Stream credits

### Credits - Add Manual Entry

Adds someone to your credits by hand.

| Setting | Default | Notes |
|---|---|---|
| Username | `%user%` | Twitch login or identifier. Supports `%variables%`. |
| Display Name | `%displayName%` | Display name shown in credits. Defaults to Username if blank. Supports `%variables%`. |
| Section Tag | `Manual` | Optional tag to filter into specific 'Action-Added Entries' sections via Detail Filter. Supports `%variables%`. |
| Amount | `1` | Numeric amount (for {amount} formatting and sorting). Supports `%variables%`. |
| Detail / Role |  | Role or detail text (for {detail} formatting). Supports `%variables%`. |
| Avatar URL |  | Leave blank to auto-resolve Twitch avatar from Username. Supports `%variables%`. |

It shows up in a credits section that uses **Action-Added Entries**.

### Credits - Mark Start Checkpoint

Marks a manual start checkpoint timestamp for credits time windows.

| Setting | Default | Notes |
|---|---|---|
| Credits Profile |  | Leave blank to set a global checkpoint and update all checkpoint profiles, or specify a profile name. |
| Checkpoint Label |  | Optional label (e.g., 'Subathon Day 2'). Supports `%variables%`. |

**Gives you:** `%creditsCheckpointUtc%`, the time that was marked.

### Credits - Pause / Resume

Pauses, resumes, toggles, or restarts the rolling Stream Credits overlay.

| Setting | Default | Notes |
|---|---|---|
| Credits Profile | `Default` | Profile name to control. Supports `%variables%`. |
| Playback Action | Toggle Pause / Resume | **Choices:** Toggle Pause / Resume, Pause, Resume, Restart from Beginning |

### Credits - Play / Roll

Starts the credits.

| Setting | Default | Notes |
|---|---|---|
| Credits Profile | `Default` | Profile name to roll. Supports `%variables%`. Leave blank for 'Default'. |
| Time Window Override |  | **Choices:** Use Profile Default, Since Current Stream Start, Last Completed Stream, Rolling Lookback (Minutes), Since Manual Checkpoint |
| Lookback Minutes |  | Used when Time Window Override is Rolling Lookback. Supports `%variables%`. |
| Data Mode |  | **Choices:** Live Events, Test Mode (Fake Sample Data), Test Mode (Viewers from DB) |

### Credits - Stop / Hide

Stops and hides the Stream Credits overlay.

| Setting | Default | Notes |
|---|---|---|
| Credits Profile | `Default` | Profile name to stop (leave empty for 'Default', or '*' for all). Supports `%variables%`. |

## AI

### OpenAI Prompt

Asks OpenAI a question and stores the answer. It needs an OpenAI key under **Settings → Integrations**.

| Setting | Default | Notes |
|---|---|---|
| Prompt | Required | Prompt to send to OpenAI. Supports variables like `%user%`, `%rawinput%`, `%message%`, `%ViewersContext%`, `%MentionedViewers%`. |
| Instructions (System Prompt) |  | System behavior instructions for the AI. Supports variables like `%ViewersContext%`, `%MentionedViewers%`, `%streamer%`. |
| Model | gpt-5.1 | Select or type an OpenAI model name. **Choices:** gpt-5.1, gpt-4.1, gpt-4.1-mini, gpt-4.1-nano, gpt-4o, gpt-4o-mini, o3-mini, o1 |
| Max Output Tokens | `200` | Maximum token count for the response (default: 200). 1 to 4096 |
| Service Tier | default | Processing tier ('flex' offers lower cost for eligible models). **Choices:** default, flex, auto |
| Enable Web Search Tool | Off | Allow OpenAI to browse the web for up-to-date information. |
| Allowed Search Domains |  | Comma or newline separated domains to restrict web search (e.g. starcitizen.tools, finder.cstone.space). Leave blank for all. |
| Remember Conversation History | Off | Maintains conversational memory using OpenAI PreviousResponseId. |
| Conversation Session Key | `%UserId%` | Identifier parameter used to track conversation history per user (e.g., `%UserId%` or `%user%`). |
| Output Variable Name | `AiResponse` | Name of the variable to store the AI response in (e.g. `%AiResponse%`). |
| Sanitize For Twitch Chat | On | Removes markdown link formatting and converts line breaks into single-line text. |

**Gives you:** `%AiResponse%`, or the name you chose. Follow it with a **Send Message** step to post the answer.

Only this step understands `%ViewersContext%`, `%ChannelContext%`, `%MentionedViewers%` and `%ActiveViewers%`, which tell the model who is in chat.
