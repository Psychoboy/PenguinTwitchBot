# Timers

A timer starts an action again and again: a reminder to follow, a link to your Discord, a nudge to drink water.

The quickest way is the **Timed announcements** recipe. Give it up to five messages and it sets up everything below.

## Make one yourself

1. Make an [action](/actions/) for each message.
2. In **Actions → Timers**, click **New Timer Group**. Fill in the settings and click **Save**.
3. Under **Actions in This Timer Group**, click **Add Action** and choose them.

Each time the timer goes off, it runs **one** of its actions. It goes through all of them in a random order before repeating any.

## Settings

| Setting | Default | What it does |
|---|---|---|
| Minimum Interval (seconds) | 300 | The shortest wait between runs |
| Maximum Interval (seconds) | 900 | The longest wait. The bot picks a random time between the two. Make them equal for a fixed time |
| Minimum Messages | 15 | How many chat messages there must be since the last run, so the bot doesn't talk to an empty room |
| Active | On | Turns the timer on |
| Repeat | On | Off means it runs once, then turns itself off |
| Shuffle | On | Has no effect. The order is always random |
| Online Only | On | Only runs while you're live |

Some useful times: 300 is 5 minutes, 900 is 15 minutes, 1800 is 30 minutes.

## Good to know

- When you go live, online-only timers start a fresh countdown, and the message count goes back to 0.
- The first run doesn't wait for the minimum messages.
- If the time is up but chat has been quiet, it runs once enough messages have arrived.
- **Run Timer Group Now** runs it straight away, whatever chat is doing.
- A timer's action has no viewer, so `%user%` is your channel name.

## Turn a timer on and off from chat

Add a **Toggle Timer Group Enabled** step to an action. For example, make `!quiet` turn your reminders off during a boss fight, and `!unquiet` turn them back on.

## It isn't running

- Is it **Active**, and does it have at least one action that's **Enabled**?
- Are you live? If not, turn **Online Only** off, on both the timer and the action.
- Has chat sent enough messages?
- Is there a **Timers** page in the menu? If not, turn on the **AutoTimer** feature under **Configuration → Bot Settings**.

For a countdown that viewers can see, use the [stream timer](/reference/features/stream-timer/overview).
