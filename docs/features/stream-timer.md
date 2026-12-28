# Stream timer

A timer on your overlay that counts up or down: a break, a subathon, a speedrun or "starting soon".

## Set it up

1. In the [Overlay Editor](/features/overlay-editor), click **Add Widget → Timer**, place it and save.
2. Open **Overlays & OBS → Stream Timer**.
3. Choose **Count down** or **Count up**, and type a **Starting time**. `90` is 90 seconds and `00:05:00` is five minutes.
4. Apply it. The time appears on the overlay without starting.
5. Click **Start** when you're ready.

## Count down to a date and time

For New Year, a birthday or an event that starts at a set time.

1. Under **Count down to a date and time**, choose when it should reach zero. This uses the time zone of the device you're on.
2. Click **Start countdown**. It starts right away.

For an event more than a day away, set the widget's **Format** to **Days**. To show a message at the end, such as `Happy New Year!`, fill in **Text at zero** in the widget's settings.

It keeps going if the bot restarts. If you stop it, starting it again still ends at the time you chose. Changing the time or direction, or resetting it, turns it back into a normal timer.

To make something happen at zero, use the [Stream Timer Reached Zero](/actions/triggers#timers-and-schedules) trigger. The bot has to be running at that moment: a countdown that ends while it's off doesn't run its actions later.

## Control it

| Button | What it does |
|---|---|
| Start, Stop | Runs and pauses it. Starting again continues where it stopped |
| Reset to zero | Back to 0 |
| Add, Remove | Changes the time by the amount you type. It never goes below zero |
| Set to | Jumps to that time |
| Quick adjust | Adds 10 seconds up to 10 minutes |

**New Timer** adds another one, such as `Subathon` next to `Default`. Choose which timer a widget shows in its settings.

## Use it in actions

These steps control a timer: [Start, Stop, Add Time, Remove Time, Show/Hide](/actions/sub-actions#stream-timer). Type the timer's name in each, or leave it empty for `Default`.

### A subathon

1. Make a timer called `Subathon`, set it to count down from `04:00:00` and start it.
2. Make one action for each thing that adds time:

| Trigger | Step |
|---|---|
| New Subscriber, Resub | Overlay Timer - Add Time: `300` |
| Gifted Subs | Overlay Timer - Add Time: the number of gifts times 300, using a [sum](/actions/variables#sums) |
| Cheer | Overlay Timer - Add Time: `$math(%bits% * 1)$` |

3. For the end, make an action with the [Stream Timer Reached Zero](/actions/triggers#timers-and-schedules) trigger, for example to switch scene or roll the [credits](/features/credits).

Find each event's variables under [Twitch events](/actions/triggers#twitch-events).

### A break command

`!brb` for moderators:

| Step | Settings |
|---|---|
| Overlay Timer - Start | Direction `Count down`, start time `00:05:00` |
| Overlay Timer - Show/Hide | `Show` |
| OBS - Set Scene | Your break scene |
