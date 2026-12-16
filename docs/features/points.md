# Points in detail

Everything about the bot's own points: types, commands, earning, limits and tax. For a quick start, see [Points and loyalty](/guides/points).

All of this is under **Configuration → Points & Rewards → Point Settings**.

## Point types

A point type is a separate balance, with its own name and its own commands. The bot starts with one, called **Points**.

Reasons to add another:

- **Giveaway tickets,** so nobody gambles their entries away
- **Tokens** for one risky game
- **A seasonal currency** that you delete when the event ends

To add one, type a name, click **Auto-Generate Commands** and save. You can rename a type at any time and nobody loses points. Deleting a type deletes everyone's balance of it. The first type can't be deleted.

## Commands

Each type has five commands. For a type called **Tickets**, Auto-Generate makes these:

| Command | Who | What it does |
|---|---|---|
| `!gettickets` | Everyone | Shows your own balance and rank |
| `!addtickets name 100` | Streamer | Gives points |
| `!removetickets name 100` | Streamer | Takes points |
| `!settickets name 100` | Streamer | Sets the balance |
| `!addactivetickets 100` | Streamer | Gives points to everyone active |

Click the arrow next to a type to see its commands, and the pencil to rename them. You'll probably want to rename the first one to something short, such as `!tickets`.

Taking points only works if the person has that many. If they don't, the bot says so and their balance stays the same. A balance can't be set below 0.

`!loyalty` shows a viewer their watch time, points and message count together. `!top10`, `!top5`, `!toptime` and `!loudest` show the leaders. See [all commands](/reference/commands#points).

## Earning by watching

The **Passive Points** tab pays viewers while you're live. Each point type has its own settings.

| Setting | Default | What it does |
|---|---|---|
| Enable | Off | Pays this type |
| Payout Interval (Minutes) | 5 | How often it pays, from 1 to 1440 minutes |
| All Viewers | 0 | For everyone in chat |
| Active Viewers | 0 | Extra for active viewers |
| Subscribers | 0 | Extra for subscribers |

The amounts add up:

| Viewer | Gets |
|---|---|
| Watching quietly | All Viewers |
| Active | All Viewers + Active Viewers |
| Subscriber, talking or not | All three |

**Active** means they chatted in the last 15 minutes, or typed `!lurk` in the last hour. [Known bots](/features/community#known-bots) get nothing.

The page shows what each kind of viewer earns per hour, so you can check the numbers before saving.

## Maximum bet

The **Max Bet** tab sets the most a viewer can bet with each point type. It starts at 200,000,069.

A game can have its own limit, higher or lower. If the game's limit is `0`, it uses the one here. It applies to Gamble, Slots, Heist, Roulette, Duel and Steal. See [Chat games](/features/chat-games).

## Tax

Tax slowly removes points from people who stop coming, so old balances don't rule the leaderboard.

| Setting | Default | What it does |
|---|---|---|
| Enabled | On for your first point type, off for others | |
| Inactive Days | 1 | Only viewers not seen for this long pay |
| Minimum Balance | 25,000 | Only balances above this are taxed |
| Tax % | 1 | How much is taken each time |
| Maximum Deduction | 200,000,069 | The most taken from one viewer at a time |

It runs once, 30 minutes after your stream ends, unless you've gone live again. Chat isn't told.

::: warning It's on from the start
With the defaults, someone with 100,000 points who skips a day loses 1,000 after your stream. Turn it off if you don't want that.
:::

## Leaderboards

In **Top Leaderboards**, choose the point type that `!top5` and `!top10` show. People can ask for another one by its exact name: `!top10 Tickets`.

Viewers can also see leaderboards on your bot's website.

## Which points each feature uses

A game or reward uses one point type for what it takes and what it pays. Choose it on that feature's own page:

| Feature | Where |
|---|---|
| Chat games | **Games → Chat Games** |
| Overlay games | Each game's page |
| Raffles | **Games → Raffle Defaults** |
| Giveaways | **Giveaways → Giveaway Settings** |
| Subs, cheers and the stream bonus | **Loyalty Bonuses** |
| Raids you send | **Raid Rewards** |
| `!first`, Add Active and Mod Spam | **Point Settings → Point Activities** |
| Anything else | **Point Settings → Misc Point Assignments** |

## Point activities

These are in the **Point Activities** tab.

### First

`!first` pays the first viewers who type it each stream. Only works while you're live, once per viewer.

| Setting | Default | What it does |
|---|---|---|
| Maximum Claims | 200 | How many viewers can claim |
| Starting Award | 100 | What the first person gets |
| Award Decrease per Claim | 0.5 | How much less each next person gets |

With the defaults, 1st gets 100, 3rd gets 99 and 101st gets 50. `!resetfirst` lets everyone claim again.

### Add Active

`!addactive 20` gives 20 points to everyone active. If you type it several times quickly, the amounts are added together and given out once, after the delay.

| Setting | Default | What it does |
|---|---|---|
| Max Points | 100 | The most one command can give. Larger numbers are lowered to this |
| Delay (seconds) | 5 | How long to wait before paying |

### Mod Spam

A moderator types `!modspam`, and for a random time the bot quietly collects small random amounts, then gives the total to everyone active. The cooldown is 20 minutes unless you change it under **Default Commands**. It pays the same point type as Add Active.

| Setting | Default |
|---|---|
| Min Time, Max Time (seconds) | 15 and 30 |
| Min Points, Max Points | 1 and 5 |

## Use points in actions

The steps under **Points & Rewards** give, take, check and move points. See [Points and channel points](/actions/sub-actions#points-and-channel-points), or set a [Point Cost](/actions/commands#point-cost) on a command.
