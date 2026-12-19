# Giveaways

Give away a real prize. Viewers spend points on entries, and each entry is a chance to win.

For quick prizes paid in points, use a [raffle](/guides/raffles) instead.

::: warning Check the rules first
Giveaways where people pay with something of value are restricted in many countries. Read Twitch's rules and your local law, and write clear terms.
:::

## Set one up

1. Open **Giveaways → Giveaway Settings**.
2. Under **Current Giveaway**, enter the prize. You can add an image address, a tier and more details.
3. Under **Entry Settings**, choose the **Point Type** and the **Points Per Entry**.
4. Check **Giveaway Rules**, **Prize Tiers & Cooldowns** and **Terms & Conditions**. The bot comes with example text for all three. **Replace it with your own** before viewers see it.
5. Save each section.

Viewers see all of this on the **Giveaway** page of your bot's website.

::: tip Use a separate point type
Make one called Tickets and pay it out for watching. People can't gamble their entries away, and resetting the giveaway won't touch their normal points.
:::

## How viewers enter

| Command | What it does |
|---|---|
| `!enter 5` | Buys 5 entries |
| `!enter max` or `!enter all` | Buys as many as they can afford |
| `!entries` | Shows how many they have |

They can also enter on the website. They can add entries as often as they like, with no limit, until you close it. Points are spent straight away.

## Pick a winner

1. Open **Giveaways → Draw Giveaway**.
2. Click **Close Giveaway**. Nobody can enter now.
3. Click **Draw Winner**. The bot picks one entry at random, announces it in chat and adds it to the history.
4. For another winner, click **Draw Winner** again.

Someone with 10 entries is ten times as likely to win as someone with 1.

- If you draw without closing first, the bot closes it for you.
- **Winners stay in the draw.** If you draw again, the same person can win again. To prevent that, add them to the [exclusions](#leave-someone-out) before the next draw.
- **Re-open Giveaway** lets people enter again and keeps the entries.

From chat, the streamer can use `!open`, `!close`, `!draw`, `!setprize name of prize` and `!resetdraw`.

## Call it off and refund

To cancel a giveaway, or if you left one open by mistake, open **Draw Giveaway** and click **Close & Refund**. It closes the giveaway, removes every entry and gives each viewer their points back, including anyone on the exclusion list.

Refunds use the current **Points Per Entry** and **Point Type**. If you changed either since people entered, set it back first.

If someone can't be refunded, they keep their entries and the page tells you who. Click the button again to retry; nobody is paid twice.

## Start the next one

Entries stay until you reset, so a giveaway can run over several streams.

::: danger Reset takes everyone's points
**Reset Giveaway** deletes all entries **and everyone's balance of the giveaway's point type**, so each giveaway starts from zero. If you use your normal points for giveaways, everyone loses them.

- On **Giveaway Settings**, the button makes a backup first. On **Draw Giveaway**, it doesn't.
- `!resetdraw` in chat only deletes the entries. Balances stay.
:::

## Leave someone out

In **Giveaways → Giveaway Exclusions**, add a username, an optional end date (in UTC) and a reason. Use it for someone who just won, or who entered with several accounts.

Excluded people can still buy entries, but they're never picked, and the bot doesn't tell them. After the end date they're back in, without you doing anything.

An exclusion stays with the Twitch account, so changing their name doesn't get anyone back in. **Not matched** next to a name means the bot couldn't find an account for it, so nobody is excluded. If you know the new name, add it and delete the old one.

## Past winners

**Giveaways → Giveaway History** lists every winner with the date, prize and tier. Click the pencil to correct the prize or note an email address and who claimed it. Winners appear under their current name, or the name they won under if it's marked **Not matched**.

Emails and claim details are hidden behind dots so you can open the page on stream. Click the eye to show them.

Nothing is filled in for you: ask the winner how to reach them.

## Show how people earn points

The **Passive Earnings** text appears on the viewer page. Click a variable to insert it, and the numbers stay correct when you change your [passive points](/features/points#earning-by-watching):

| Variable | Becomes |
|---|---|
| `{PointType}` | The point type's name |
| `{Interval}` | Minutes between payouts |
| `{AllViewers}`, `{ActiveViewers}`, `{Subscribers}` | What each adds |
| `{ActiveTotal}`, `{SubTotal}` | What active viewers and subs get in total |
| `{AllViewersPerHour}`, `{ActiveTotalPerHour}`, `{SubTotalPerHour}` | The same per hour |
| `{PointsPerEntry}` | The price of an entry |

## Prove it's fair

Under **Fairness Diagnostics**, click **Run Report Now** to run the draw 100,000 times without picking a real winner. The table compares how often each person should win with how often they did. The closer, the better.

Turn on **Enable Monte Carlo report generation on Close** to make one automatically, and **Export CSV** to share it. The last 20 are kept until the bot restarts.
