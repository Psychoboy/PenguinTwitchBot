# Points and loyalty

Viewers earn points for watching and taking part, then spend them on games, raffles and anything you build. These are the bot's own points, separate from Twitch's channel points.

## Name your points

Open **Configuration → Points & Rewards → Point Settings**. One type, **Points**, already exists. Click its pencil to rename it.

You can add more types. A second one, such as "Tickets", is handy for giveaways, because people can't gamble their entries away.

## Let viewers earn them

Viewers earn nothing for watching until you turn it on:

1. Open the **Passive Points** tab and enable it for your point type.
2. Choose how often it pays, and how much for:
   - **All viewers:** everyone in chat
   - **Active viewers:** extra for people who talk
   - **Subscribers:** extra for subs

The amounts add up: a subscriber gets all three. Points are only paid while you're live.

As a starting point, every 5 minutes try 5 for all viewers, 5 more for active ones and 5 more for subscribers.

## Reward bigger moments

Under **Configuration → Points & Rewards → Loyalty Bonuses**:

- **Twitch events** pay for subs, gifted subs and cheers.
- **Bonus Tickets** gives viewers a bonus once per stream. They claim it with a button on your bot's website while you're live.

**Raid Rewards** pays viewers who join you when you raid another channel.

## Commands

| Command | What it does |
|---|---|
| `!getpoints` | Shows your balance |
| `!top10` | Shows the top viewers |
| `!addpoints name 100` | Gives points (streamer only) |
| `!removepoints name 100` | Takes points (streamer only) |

You can rename them, for example to `!points`, or change who may use them. Expand a point type in **Point Settings** to see its own commands.

## Ways to spend them

- [Games](/guides/games): choose a point type on each game's page.
- [Raffles](/guides/raffles): pay the prize in points.
- **Your own ideas:** set a [Point Cost](/actions/commands#point-cost) on a command, or use **Check Points** and **Manage Points** steps in an action.

**More:** [Point types](/reference/features/point-settings/currencies) · [Passive points](/reference/features/point-settings/passive-points) · [Loyalty bonuses](/reference/features/loyalty-bonuses/events)
