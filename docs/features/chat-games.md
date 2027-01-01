# Chat games

Games viewers play by typing a command. Nothing shows on your stream, so there's nothing to add to OBS. For games on screen, see [Games on stream](/guides/games).

Open **Games → Chat Games** and choose one. Each game has the same parts:

- **Commands:** rename the command, or change its rank, cooldown and cost
- **Settings:** the point type, odds, limits and messages
- **Automation:** run an [action](/actions/) for each result, such as a sound for a jackpot

Viewers need [points](/features/points) to bet.

::: tip The numbers here are only the starting values
The bot comes with odds, bets, payouts and cooldowns that work, and you can change them to suit your channel. Each game below lists its settings with their defaults, and says so when something is fixed.
:::

## All games

| Game | Type | Bet or cost |
|---|---|---|
| [Gamble](#gamble) | `!gamble 100` | The viewer chooses |
| [Slots](#slots) | `!slots` or `!slots 100` | None, or the viewer chooses |
| [Heist](#heist) | `!heist 100` | The viewer chooses |
| [Roulette](#roulette) | `!roulette 100` | The viewer chooses |
| [Duel](#duel) | `!duel name 100` | The viewer chooses |
| [Steal](#steal) | `!steal name` | A random amount in your range |
| [Free-for-all](#free-for-all) | `!ffa` | You set it |
| [Defuse](#defuse) | `!defuse red` | You set it |
| [Dice roll](#dice-roll) | `!roll` or `!dice` | None |
| [First](#first) | `!first` | None |

For Gamble, Slots and Heist, the bet can be a number, `all`, `max` or a percentage, such as `50%`. `all` and `max` stop at the [maximum bet](/features/points#maximum-bet), which you set for each point type.

### Cooldowns

A command's cooldown is how long one viewer waits before using it again. Change it with **Edit** on the game's **Commands** tab:

| Game | Default cooldown |
|---|---|
| Gamble, Dice roll | 3 minutes |
| Steal | 5 minutes |
| Slots, Duel | 10 minutes |
| Roulette | 20 minutes |
| Defuse | 10 seconds |

Heist and Free-for-all have a pause between rounds for everyone instead. That's in the game's own settings.

## Gamble

`!gamble 100` rolls a number from 1 to 100. Rolling higher than your **Minimum to Win** pays the bet times your **Win Multiplier**.

Rolling exactly the **Jackpot Roll** wins the jackpot, but only while you're live. The jackpot grows with every lost bet and goes back to the starting amount when someone wins. The share a winner gets depends on how close their bet was to the maximum bet.

`!jackpot` shows the amount.

| Setting | Default | What it does |
|---|---|---|
| Minimum to Win | 48 | A roll has to be **higher** than this to win. Raise it to make winning harder |
| Win Multiplier | 2 | What a win pays. `2` doubles the bet |
| Jackpot Roll | 69 | The number that wins the jackpot |
| Starting Jackpot | 1,000 | Where the jackpot starts after each win |
| Jackpot Contribution | 0.10 | How much of each lost bet goes into the jackpot. `0.10` is 10% |
| Minimum Bet | 5 | The smallest bet |

::: tip Keep points from piling up
With the defaults, viewers win slightly more than half the time, so balances grow. Set **Minimum to Win** to 52 or more if they grow too fast.
:::

## Slots

`!slots` spins three emotes. Without a bet it's free and pays small prizes. With a bet, the bet is multiplied.

| Setting | Default | What it does |
|---|---|---|
| 3 of a Kind (with bet) | 3.5 | Pays the bet times this |
| First 2 Match (with bet) | 2.5 | When the first two are the same |
| Last 2 Match (with bet) | 1.5 | For any other pair |
| 2 of a Kind (from prize pool) | 0.3 | The part of the free prize that a pair pays |
| Emotes | 5 emotes | Which emotes spin, from 3 to 12. Fewer emotes means more wins |
| Winning Messages, Losing Messages | A built-in list | What the bot adds after a spin, picked at random. One per line, and `{Name}` is the viewer. Empty means no message |

**Fixed:** the free prizes, from 50 to 1,000 points depending on the emote, and the smallest bet, which has to be more than 25.

## Heist

Someone starts with `!heist 100`, and others join with their own bets until the join window ends. Each person then escapes or gets caught. Survivors get their bet back, plus their bet times the multiplier. The rest lose theirs.

| Setting | Default | What it does |
|---|---|---|
| Join Window (seconds) | 300 | How long others can join |
| Cooldown (seconds) | 300 | The pause before the next heist |
| Minimum Bet | 100 | The smallest bet |
| Win Multiplier | 1.5 | What survivors win on top of their bet. At `1.5`, a bet of 100 gets back 250 |
| Game Stages | | The four parts of the story |

**Fixed:** everyone has a 60% chance to escape, however big the crew is.

## Roulette

`!roulette 100` rolls a number and doubles the bet if it's high enough.

| Setting | Default | What it does |
|---|---|---|
| Must Beat (1-99) | 52 | A roll has to be higher than this to win |
| Max Per Bet | 500 | The most in one go. `0` uses the limit for the stream |
| Per-Stream Limit | 1,000 | The most one viewer can bet in a stream. `0` uses the maximum bet |
| Live Only | On | Turn off to allow it while you're offline |

## Duel

`!duel name 100` challenges someone for points. They type `!accept` or `!deny`. The winner takes both bets.

| Setting | Default | What it does |
|---|---|---|
| Minimum Wager, Maximum Wager | 1 and 100 | The range of bets. A maximum of `0` uses the maximum bet |
| Win Chance (%) | 50 | The chance for whoever made the challenge |
| Challenge Timeout (minutes) | 2 | How long they have to answer |

## Steal

`!steal name` tries to take a random amount from someone. If it fails, the thief pays them instead. It only works while you're live.

| Setting | Default | What it does |
|---|---|---|
| Minimum Transfer, Maximum Transfer | 100 and 10,000 | The range of the random amount. A maximum of `0` uses the maximum bet |
| Success Chance (%) | 33.3 | How often it works |

Both people need at least **Maximum Transfer** points. If the other person has less, the thief gives them points instead.

## Free-for-all

`!ffa` starts a game, and anyone can join with the same command until the join window ends. One person is picked at random and wins all the entries. If nobody else joins, the entry is returned.

| Setting | Default | What it does |
|---|---|---|
| Entry Cost | 100 | What each person pays |
| Join Window (seconds) | 60 | How long others can join |
| Cooldown (seconds) | 300 | The pause before the next game |

## Defuse

`!defuse red` cuts a wire. One wire is right, and it pays about three times the cost with the default settings.

| Setting | Default | What it does |
|---|---|---|
| Cost | 500 | What a try costs |
| Multiplier | 3 | About how many times the cost a win pays. At least 2 |
| Wires | red, blue, yellow | Your own list, separated by commas. At least 3. More wires means worse odds |

A win pays a random amount around **Cost × Multiplier**. It can be higher or lower by up to **Cost ÷ Multiplier**:

| Cost | Multiplier | A win pays |
|---|---|---|
| 500 | 2 | 750 to 1,250 |
| 500 | 3 | 1,334 to 1,666 |
| 500 | 5 | 2,400 to 2,600 |

::: tip Match it to the number of wires
With 3 wires, viewers win about one time in three, so a multiplier of 3 gives back roughly what they spend. A higher one means balances grow over time.
:::

## Dice roll

`!roll` throws two dice, and doubles pay. It's free.

| Pair | Default prize |
|---|---|
| Snake Eyes (double 1s) | 40 |
| Hard Four (double 2s) | 160 |
| Hard Six (double 3s) | 360 |
| Hard Eight (double 4s) | 640 |
| Hard Ten (double 5s) | 1,000 |
| Boxcars (double 6s) | 1,440 |

Set a pair to `0` for no prize.

## First

`!first` rewards the first people in your stream. Each person gets a little less than the one before, and can claim once for each stream.

| Setting | Default | What it does |
|---|---|---|
| Maximum Claims | 200 | How many people can claim |
| Starting Award | 100 | What the first person gets |
| Award Decrease per Claim | 0.5 | How much less each next person gets |

`!resetfirst` starts over.

## Change the messages

Most games let you rewrite what the bot says. Each box shows the words you can use, such as `{Name}`, `{Points}` and `{PointType}`. They only work in the messages that list them.

## Less chat noise

At the top of the **Games** page:

| Setting | What it does |
|---|---|
| Suppress Built-in / Game Cooldown Replies | No "still on cooldown" messages from games and built-in commands |
| Suppress Automated Point-Add Replies | No message when an action gives points by running a point command |

## Turn a game off

Use the **Game enabled** switch on the game's page. The viewers' command list hides it too.

**More:** [Triggers for games](/actions/game-triggers) · [All commands](/reference/commands)
