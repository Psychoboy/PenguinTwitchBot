# Queues and history

## Queues

Every [action](/actions/) runs in a queue. The queue decides whether actions can run at the same time.

Most of the time you can ignore this. You need your own queue when actions get in each other's way: two alerts talking over each other, or an OBS scene changing back too early.

### Stop actions from overlapping

1. In **Actions → Queues**, click **Add New Queue**. Call it something like `Alerts`.
2. Turn on **Blocking Queue** and save.
3. Open each action that shouldn't overlap and set its **Queue Name** to `Alerts`.

They now run one at a time, in the order they were triggered. An action counts as running until its last step ends, so add a **Delay** step as long as the sound or video. Otherwise the next one starts while it's still playing.

### Settings

| Setting | What it does |
|---|---|
| Queue Name | The name you choose in an action |
| Blocking Queue | One action at a time |
| Max Concurrent Actions | For a queue that isn't blocking, how many can run at once |
| Enabled | Off means actions sent to it don't run |

The **Default** queue runs many actions at once. How many depends on your computer. You can't change or delete it.

An action whose queue has been deleted uses the Default queue.

### Pause and clear

**Clear Queue** throws away everything that's waiting. Use it when a flood of redeems has built up.

::: warning Pausing throws actions away
While a queue is paused, new actions aren't saved for later. They're dropped, and so are the ones that were waiting.
:::

### What the numbers mean

**Pending** is waiting, **Currently Executing** is running now, and **Completed** is how many have finished. If Pending keeps growing, the queue is getting actions faster than it can run them. Shorten the delays or add a cooldown.

## History

**Actions → Action History** shows what ran, when, and what went wrong. Look here first when an action doesn't do what you expect.

Search by name, or filter by result. To read it while your stream is busy, pause the live updates.

Click **View Details** on a line to see:

- each step, how long it took, and its **error** if it failed
- the **variables** the action had, with their values
- which action started it, and which ones it started

It keeps the last 1,000 runs, and only until the bot restarts.

### Find out why something didn't work

| What you see | What it means |
|---|---|
| Nothing in the list | The trigger never fired, the action is off, or it's **Online Only** and you're offline |
| Failed | Open the details. The error is on the step that stopped it |
| Completed, but nothing happened | A step was skipped or sent somewhere you can't see. For alerts, check your [overlay](/help/troubleshooting#alerts-don-t-appear-in-obs) |
| A step you expected is missing | It's turned off, its feature is turned off, or a **Break** or **If/Else** went another way |
| `%something%` in a message | That variable doesn't exist here. Compare it with the list in the details |
