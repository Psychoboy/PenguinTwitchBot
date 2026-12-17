# Games on stream

There are two kinds. **Overlay games** appear on your stream: parachute drops, plinko, balloons, curling, golf, racing, Platforms Roulette, a space expedition, a claw machine, a prize wheel and fishing. **Chat games** happen in text: gamble, slots, heist, duel, roulette and others.

![The games page](/screenshots/games.png)

## Turn on your first overlay game

Let's use Parachute Drop, where viewers try to land on a target:

1. Open **Games → Overlay Games → Parachute Drop**.
2. Turn on **Enable Parachute Drop** and click **Save All Settings**. Overlay games are off until you do this.
3. Open **Stream Tools → Overlay Editor**, click **Add Widget → Parachute Drop**, and **Save**. If your overlay isn't in OBS yet, [add it](/guides/alerts#_2-add-it-to-obs).
4. Back on the game's page, click **Launch Test Parachute Drop**. Someone should fall across your stream.
5. Viewers can now type `!drop`, or `!drop` followed by an emote.

The other overlay games work the same way.

## Give out prizes

On a game's **Automation & Messages** tab, click **Set Up** next to a result, such as a win or a bullseye. The wizard makes an ordinary action that gives points or posts a message. Open that action later to add a sound, an alert or anything else.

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
