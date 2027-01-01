# UFO claw

A claw machine on your stream that grabs a prize or a viewer. Unlike a real one, it always wins something.

Open **Games → Overlay Games → UFO Claw**.

## Set it up

1. On the **Prize Sets** tab, click **Add Prize Set** and add prizes.
2. On **Appearance & Sound**, turn on **Enable UFO Claw**. Save.
3. Add the **UFO Claw** widget in the [Overlay Editor](/features/overlay-editor), covering the whole canvas.
4. Click **Show**, then **Grab**.

::: warning The overlay must be open in OBS
The result only counts when the overlay finishes the animation. If it isn't running, click **Hide** to finish that grab.
:::

## Prizes

| Field | What it does |
|---|---|
| Prize | The name shown on stream |
| Value | Optional, for use in an action. It isn't paid out by itself |
| Weight | How likely it is. Weights 1 and 3 give 25% and 75%. 0 never wins |
| Color, Artwork | How it looks. Leave the color for an automatic one. The size of a ball says nothing about its odds |

**Remove winners until reset** takes each winner out of the pool, for a set of prizes that can only be won once. **Reset Winners** puts them back.

## Draw a viewer

1. Set **Mode** to **Viewers** and click **Open Fresh Entries**. This clears the last round.
2. Viewers type `!joinclaw`. Everyone gets one equal entry.
3. **Close Entries** when you're ready, then **Grab**.

Someone who joins during a grab counts for the next one.

## How it looks and sounds

| Setting | What it does |
|---|---|
| Grab Duration, Reveal Hold, Travel Speed | Timing. A grab takes 20 seconds by default |
| Suspense drop and re-catch | Sometimes the claw drops a prize and tries again. This never changes the winner |
| Suspense chance, Maximum suspense drops | 20% at first, and up to 5 drops |
| Auto-hide after reveal | Hides it when it's done |
| Left and Right Safe Gap | Keeps it away from your camera |
| Show prize pit background | Turn off to show only the balls |
| Artwork and sounds | Use your own from the Media Library |

## Messages

Every message is on the **Messages & Chat** tab. Clear a field to turn that message off, or click the restore icon to get the default back.

**Announce Claw Status in Chat** controls the announcements and results. It's off at first. If an action already posts the result, turn one of them off so it isn't said twice.

| Message | When it's used | Placeholders |
|---|---|---|
| Entries Open, Entries Closed | Viewer entries open or close | `{count}` (Closed only) |
| Grab Start | The claw starts moving | `{set}`, `{count}` |
| Prize Result | The claw grabs a prize | `{winner}`, `{value}`, `{set}`, `{count}` |
| Viewer Result | The claw grabs a viewer | `{winner}`, `{count}` |
| Entries Not Open, Draw Full | Someone can't join | `{user}`, and `{max}` for Draw Full |
| Viewer Joined, Viewer Already Joined | Someone types `!joinclaw`. Empty at first to keep chat quiet | `{user}`, `{count}` |
| Overlay result text | Shown on stream at the reveal | The same as the result messages |

Replies to `!joinclaw` don't depend on the switch. `%WinningMessage%` in an action is the Prize Result or Viewer Result message, even when the switch is off.

## Give the prize

On the **Automation** tab, make an action for the result. Useful variables:

| Variable | What it is |
|---|---|
| `%WinningLabel%` | The prize, or the viewer's name |
| `%WinningValue%` | The prize's value |
| `%WinningUserId%`, `%WinningDisplayName%` | The viewer who was drawn |
| `%IsViewerDraw%` | `true` when a viewer was drawn |
| `%EntriesCount%` | How many were in the pool |

When you draw a viewer, the action runs for that viewer, so a [Manage Points](/actions/sub-actions#manage-points) step pays the right person. When you grab a prize from the dashboard, it isn't anyone's, so name who gets it.

Use the [UFO Claw Control](/actions/game-sub-actions) step to show, grab and hide from an action. To show a prize set, choose it from the list.

[All variables](/actions/game-triggers)
