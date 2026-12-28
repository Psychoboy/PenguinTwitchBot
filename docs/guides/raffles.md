# Raffles

A raffle lets viewers type a command to enter, then picks winners and gives them points.

## Make one

1. Open **Actions → Manage Actions → Create from Recipe → Timed raffle**.
2. Enter a name and the three commands: to start it, to join and to end it early.
3. Choose the point type, how many winners there are, and the total prize. Winners share it.
4. Set how long it runs and how often the bot reminds chat.
5. Create it, then type the start command in chat.

By default anyone can join, and only moderators can start or end a raffle. Change that under **Commands → Action Commands**.

## Change how it works

The recipe makes three ordinary actions: one to start, one to join and one to end. Edit them like any other. You could add fireworks to the end, or start a raffle from a channel point reward.

Messages can use these variables:

| Variable | Becomes |
|---|---|
| `%raffle_name%` | The raffle's name |
| `%raffle_join_command%` | The command to join, without `!` |
| `%raffle_entry_count%` | How many people have entered |
| `%raffle_winner_count%` | How many will win |
| `%raffle_total_award%` | The whole prize |
| `%raffle_winners%` | The winners' names |
| `%raffle_each_award%` | What each winner gets |
| `%raffle_winner_1%`, `%raffle_winner_2%`, … | One winner's name |

## More than one

You can run several raffles at once. Give each its own **raffle key** and commands. If you copy a raffle's actions by hand, change the key in all three.

A running raffle isn't saved, so it ends if the bot restarts.

## Choose the points

**Games → Chat Games → Raffle Defaults** lists each raffle and the point type it pays. Choose one and click **Save** next to it.

A point type set on the raffle's own **Raffle Start** step is used instead. The **Action Override** column shows when that's the case. Changing the default doesn't affect a raffle that's already running.

You can also click **Create Timed Raffle** there. It's the same form as the recipe, and can pay a random total between two amounts.

## Raffle or giveaway?

Use a **raffle** for quick points during a stream. Use a **giveaway** for a real prize: viewers spend points on entries, possibly over several streams, and you draw when ready. See [Giveaways](/features/giveaways).
