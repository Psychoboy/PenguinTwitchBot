# Platforms Roulette

In **Platforms Roulette**, viewers hop onto one of several pads lined up along the edge of the stream. Once joining closes, the pads fall away one at a time until one is left. Everyone on the last pad standing wins.

## Enable the Game

Platforms Roulette is off by default. Use the **Enable Platforms Roulette** switch beside the page title and save. When it is off, new rounds do not start and queued rounds are cleared. A round that is already running finishes normally, and the stop controls keep working.

## Viewer Commands

- `!platform` hops onto a pad. The bot picks one of the emptiest pads for you.
- `!platform 3` hops onto pad 3, when **Let Viewers Pick a Pad** is on. When it is off, the number is ignored and a pad is picked for you.
- `!platform 3 Kappa` or `!platform Kappa` uses an emote (or emoji) as your character. Without one, the theme's penguin is used.

Each viewer can join a round once. The round can hold up to **Max Players Per Round** viewers.

## Starting a Round

- **Auto-start on command** (on by default): the first `!platform` opens a round.
- With auto-start off, a round only starts from `!platform start [seconds]`, the **Start Round** button, or a Start Session sub-action. Viewers who type `!platform` with no round open are told there is no round right now.
- Moderators (or the rank set in **Control Command Minimum Rank**) can use `!platform go` to close joining early, and `!platform stop` to stop the round and clear the queue. A stopped round is not scored, and fires only Round Ended.
- If another round is already running, a new start is queued and begins a few seconds after the current one ends.

Viewers logged into the bot website can also join from **Live Games** (`/play`) while joining is open, with an optional emote. When **Let Viewers Pick a Pad** is on, they can also choose a pad there; otherwise their pad is picked for them.

There is no free play: every round has a joining time, then the pads fall.

## How a Round Plays Out

1. Joining is open for the round duration (45 seconds by default). Viewers drop onto their pads.
2. When joining closes, pads fall one at a time in a random order. After each fall there is a quiet pause of **Seconds Between Falls** (4 by default, 1 to 30), then the next pad shakes and drops.
3. The falling stops when only one pad is left, or when no viewers are left standing.
4. Everyone on the last pad wins. If the last pad is empty, nobody wins that round.

Every pad has the same chance to be the last one standing. Picking a pad does not change your odds, so choosing your lucky number is just for fun.

## Suspense Effects

With **Suspense Effects** on, the overlay keeps chat guessing:
- Before each fall, the pad that is about to fall shakes, along with one or two decoy pads.
- A few times per round, a pad cracks and dips as if it is going, then holds (a false alarm).
- Before the final fall, the last pads shake together under a spotlight for a drumroll standoff, and the final pad falls in slow motion.

Turn it off for a quicker round where only the falling pad shakes.

## Score and Outcome Automations

Like the other overlay games, Platforms Roulette does not pay points itself. Each player gets a score, shown on stream and sent to the triggers as `%Score%`:
- **Score per Pad Outlasted** (2 by default) for each pad that fell before yours.
- **Win Bonus** (25 by default) on top for everyone on the last pad.

With 5 pads, a winner scores 33 and the first pad to fall scores 0.

To pay points, open the **Automation & Messages** tab on `/games/platform` and create the Outcome Automations. The defaults add `%Score%` points on **Survived** and **Fell**, only when the score is above 0, so a player on the first pad to fall doesn't cause an error. Test players from the live tester fire the same triggers, so automations can be tested before going live.

Triggers (command `platform`):
- **Platforms Roulette - Round Started**: `%TriggeredBy%`, `%Pads%`, `%Duration%`, `%Theme%`.
- **Platforms Roulette - Survived** and **Fell**: once per player, with `%User%`, `%UserId%`, `%Pad%`, `%PadsOutlasted%`, `%Score%`, `%IsWin%`.
- **Platforms Roulette - Round Ended**: `%PlayerCount%`, `%WinnerCount%`, `%WinningPad%`, `%WinnersSummary%`, `%Stopped%`.

## On Stream

- **Strip Position**: Bottom (default), Top, Left or Right. On the top and bottom, falling pads drop down off the edge. On the left and right, they slide off the side.
- **Number of Pads**: 3 to 8 (default 5).
- **Track Thickness** and **Pad Opacity** control how much of the screen the pads use.
- Crowded pads stack their players and hide names. Names come back when only two pads are left.
- The header shows the join command, the countdown and the player count while joining is open, then how many pads and players are left, then the winning pad. It stacks below the other drop games' headers when several run at once.
- Add the Platforms Roulette widget in the Overlay Editor, or use **Open Overlay** on the game's page as a 1920×1080 transparent Browser Source. That address includes your overlay key (`?key=…`), which the overlay needs to pick up a round where it is after a refresh, without replaying sounds.

## Live Tester

The tester on the settings page can start and stop a round, join as the test user, add a batch of test players, and close joining early so the pads start falling.
