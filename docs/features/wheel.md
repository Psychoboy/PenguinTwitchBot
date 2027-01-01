# Prize wheel

Spin a wheel on your stream: prizes, punishments, what to play next, or a random viewer.

Open **Games → Overlay Games → Wheel Spins**.

## Make a wheel

1. Click **New Wheel**, and give it a name.
2. Add slices one at a time, or open **Bulk Add Slices** and paste a list with one on each line.
3. Change the **Weight** of slices that should be rarer or more common. The **Chance** column shows the result. A slice with weight 2 is twice as likely as one with weight 1.
4. Clear **Enabled** to take a slice off the wheel without deleting it. Pick a **Color**, or leave it for an automatic one.
5. **Shuffle Slices** mixes the order. Click **Save Wheel**.

### Win each prize once

Turn on **Remove winners until reset**. The winning slice stays up after its spin and is gone from the next one. **Reset Winners** puts them all back; click **Show** again if the wheel is on screen.

## Show it on stream

Add the **Wheel** widget in the [Overlay Editor](/features/overlay-editor), as large as you like. Or click **Copy OBS URL** for a browser source of its own.

Then, at the top of the page, choose the wheel and click **Show**, **Spin** and, when you're done, **Hide**. Click **Show** again after changing a wheel that's on screen.

On the **Settings** tab, change how long a spin takes, the tick sound and its volume, or have the wheel hide itself after the result. These apply to every wheel, including the viewer wheel.

## Say the winner, or give the prize

The wheel itself doesn't post in chat. On the **Automation** tab, set up an action for the result:

| Variable | What it is |
|---|---|
| `%WheelSpinResult%` | The winning slice |
| `%WinningMessage%` | The wheel's **Winning Message**. Type `{label}` in it for the winning slice |
| `%WheelName%` | Which wheel |
| `%IsNameWheel%` | `true` for the viewer wheel |

A [Send Message](/actions/sub-actions#send-message) step with `%WinningMessage%` is enough. Add an [If/Else](/actions/sub-actions#logic-if-else) step to do different things for different slices.

## Draw a viewer

1. Set **Mode** to **Viewer Name Wheel** and click **Open Viewer Wheel**. This clears the last round, and the bot tells chat how to enter.
2. Viewers type `!join`. Everyone counts once, and [known bots](/features/community#known-bots) can't enter.
3. Click **Show Viewer Wheel**. Names appear as people join.
4. Click **Close Viewer Wheel**, then **Spin Viewer Wheel**.

## Commands

All of these are for the streamer, except `!join`:

| Command | What it does |
|---|---|
| `!showwheel <wheel ID>` | Shows a wheel. Its **Wheel ID** is on the **Prize Wheels** tab |
| `!spinwheel`, `!hidewheel` | Spins or hides it |
| `!opennamewheel`, `!closenamewheel` | Opens or closes entries |
| `!shownamewheel`, `!spinnamewheel` | Shows or spins the viewer wheel |

To spin it for a channel point reward, use [Execute Default Command](/actions/sub-actions#execute-default-command) steps in an action.
