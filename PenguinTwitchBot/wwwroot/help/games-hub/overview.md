# Games & Chat Pacing Guide

The **Games** hub lets you manage all overlay games, chat games, and stream-wide chat noise & pacing settings from one place.

---

## Stream Chat Pacing Modes

Use the **Quiet / Normal / Blitz** toggle (or Moderator+ chat commands) to control how often action-triggered timed overlay games (Parachute, Plinko, Balloon, Golf, Curling, Racing) and raffles can start:

| Mode | Chat Command | Behavior |
| :--- | :--- | :--- |
| **Quiet** | `!quietmode` or `!chatmode quiet` | Pauses automated/action-triggered timed games and raffles so chat stays calm for conversation. You can still start a game manually from its settings page. |
| **Normal** | `!chatmode normal` | Enforces your **Global Quiet Gap (seconds)** between any timed game or raffle ending and the next one starting. Set the gap to `0` to disable spacing in Normal mode. |
| **Blitz (BRB)** | `!blitzmode` or `!chatmode blitz` | Lifts the global quiet gap and resets any active countdown so games can run back-to-back (great for breaks or hype moments). |

> **Note on queued sessions:** Pacing gates new automated/action-triggered start requests. Sessions already explicitly queued (for example from the dashboard or during Blitz mode) drain sequentially.

---

## Chat Noise Suppression Toggles

Both toggles apply across **all modes** (`Quiet`, `Normal`, and `Blitz`) and never block explicit `SendMessage` sub-actions or built-in race/round finish announcements:

- **Suppress Built-in / Game Cooldown Replies:** Silences public cooldown rejection replies (`!command is still on cooldown...`) for built-in/default and point commands. Action Commands keep honoring their own per-command **Say Cooldown** checkbox.
- **Suppress Automated Point-Add Replies:** Silences automatic `@user, Gave you X Points...` messages when a point-add command is triggered from an Action (`ExecuteCommand`). Manual moderator point-add commands typed in chat still reply normally.

For silent website bonus claims, toggle **Announce Claims in Chat** under **Point Game Settings -> Bonus Points**.

---

## Round-End Winner Digests

Parachute Drop, Plinko, Balloon Ascent, and Golf track round winners and expose two placeholders in their **Session End Chat Message** template and `*.End` action triggers:

- `{winners_summary}` - Top winners and scores condensed into one line (for example: `PlayerA (60), PlayerB (50) +4 more`).
- `{winner_count}` - Total unique winners in the round.

Disabling per-win `SendMessage` sub-actions and placing `{winners_summary}` in the round-end message collapses dozens of win lines into a single digest.

---

## Viewer Live Games (`/play`)

Viewers logged into the bot website can use **Live Games** (`/play`), the **Live Games** homepage widget, and the **Cast Line** button on the Fishing bar to play without typing commands in Twitch chat:

- Shares the exact same per-user cooldowns, entry limits, and stream-online rules as chat commands.
- Emote-based games show a searchable picker limited strictly to emotes that viewer is authorized to use (broadcaster channel emotes listed first, falling back to global, follower, and third-party channel emotes on error).
- Respects all feature gates (`Fishing` and `DropGames`).
