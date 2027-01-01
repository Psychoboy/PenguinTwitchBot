# Games on stream

There are two kinds. **Overlay games** appear on your stream: parachute drops, plinko, balloons, golf, racing, Platforms Roulette, a space expedition, a claw machine, a prize wheel and fishing. **Chat games** happen in text: gamble, slots, heist, duel, roulette and others.

![The games page](/screenshots/games.png)

## Turn on your first overlay game

Let's use Parachute Drop, where viewers try to land on a target:

1. Open **Games → Overlay Games → Parachute Drop**.
2. Turn on **Enable Parachute Drop** and click **Save All Settings**. Overlay games are off until you do this.
3. Open **Overlays & OBS → Overlay Editor**, click **Add Widget → Parachute Drop**, and **Save**. If your overlay isn't in OBS yet, [add it](/guides/alerts#_2-add-it-to-obs).
4. Back on the game's page, click **Launch Test Parachute Drop**. Someone should fall across your stream.
5. Viewers can now type `!drop`, or `!drop` followed by an emote.

The other overlay games work the same way.

## Give out prizes

On a game's **Automation & Messages** tab, click **Set Up** next to a result, such as a win or a bullseye. The wizard makes an ordinary action that gives points or posts a message. Open that action later to add a sound, an alert or anything else.

## Scores and records

The bot remembers how everyone did in Parachute, Plinko, Balloon, Golf, Racing and Platforms. Viewers find it on your website under **Leaderboards → Games**, or in chat:

| Command | What it does |
|---|---|
| `!gamestats` | Your wins, plays and best scores. Add a game for just that one |
| `!gametop golf` | The best players of a game |

To celebrate a new best, make an action with the [New Personal Best or New Channel Record trigger](/actions/game-triggers#game-records-and-game-night). If you change the track, clear the time trial records, because old times no longer compare. The wheel and UFO claw keep past results on their **History** tab.

## Run a game night

A game night adds up points over several rounds and crowns a winner.

1. Open **Games → Game Night**. Choose which games count and what each place is worth, then click **Start Game Night**. Moderators can type `!gamenight start` and a name instead.
2. Add the **Game Night** widget in the **Overlay Editor** to show the standings.
3. Play rounds as usual. Single drops and time trials don't count, only rounds and races.
4. Click **End Game Night** or type `!gamenight end`.

Anyone can check the standings with `!gamenight`.

## Chat games

Open **Games → Chat Games** and choose one. Pick its point type and adjust the odds and messages.

| Command | Game |
|---|---|
| `!gamble 100` | Bet on a roll, with a growing jackpot |
| `!slots` | Spin for a payout |
| `!heist 100` | Rob the bank as a team |
| `!duel name 100` | Challenge another viewer |
| `!ffa` | Last one standing |
| `!roulette 100` | Risk it |
| `!defuse red` | Cut the right wire |

Viewers need [points](/guides/points) to bet.

## Keep chat readable

At the top of the **Games** page, choose a mode, or let moderators type it:

- **Quiet** (`!quietmode`) pauses automatic games, so people can talk.
- **Normal** (`!chatmode normal`) leaves a gap between games.
- **Blitz** (`!blitzmode`) removes the gap, which is good for breaks.

**More:** [All overlay games](/reference/features/drop-games/overview) · [Chat games](/features/chat-games) · [Fishing](/features/fishing) · [Prize wheel](/features/wheel) · [UFO claw](/features/ufo-claw) · [Starship Expedition](/reference/features/starship/overview) · [Themes](/reference/features/drop-games/themes)
