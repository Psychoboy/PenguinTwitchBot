# Fishing Balance Analysis

This page shows whether fishing is balanced in your channel, and helps you change prices or odds if it isn't.

## Checkup

Three questions, each with an answer, and a count of lucky casts. If something needs changing, it suggests one thing to try.

Your viewers are split into three equal groups by how much they fish: **Casual**, **Regular** and **Heavy**. Viewers who fished in only one stream are left out when there are others to go on. To look further back, change **Days of History** under **Dynamic Pricing** and calculate once.

### Are players gaining or losing gold?

This is what each group really earned per stream, minus repairs and what they lost to accidents. Buying better gear doesn't count as losing gold.

- **Good:** every group keeps at least a quarter of what it earns.
- **Keep an eye on it:** a group keeps less than that.
- **Needs a change:** a group loses gold.

If repairs are off, worn-out gear has to be bought again. The bot doesn't record that, so it's estimated from the gear players own.

After you change accidents or repairs, older streams still count until they're outside the chosen days.

### How long until the next upgrade?

For each player, the bot looks for the cheapest item in your shop that's better than what they own in that slot. It then works out how long they need to save, from their gold, their gear, how often they fish and your current settings.

- **Can Buy Now:** they already have enough gold.
- **Typical Wait:** half of the players who are saving need less time than this.
- **Can't Earn It:** their gear costs more to run than it earns.
- **Own Everything:** nothing better is for sale.

The answer is about the group you chose in **Price For**. A wait is slow when one item takes longer than a quarter of your target weeks, because that's about how long a whole set should take.

### Are the boards still moving?

For each of the last 8 weeks with catches, this counts:

- **Weight Records:** a new heaviest fish of any kind
- **New Top 10 Catches:** a catch that made the most valuable list
- **Moves Up the Gold Board:** players who climbed or entered the top 10 for gold earned

The first entries on an empty board don't count. It's slowing down when the last 4 weeks average under 5 changes, and less than half of the weeks before. That's normal late in a season, and a good time for a tournament or a reset.

### How often do casts get lucky?

This counts **Double Catches** and **Predators** in the chosen days, next to the chances in your settings. Gear with extra catch or predator boosts pushes the actual number up. A Predator only happens when there's a bigger fish to eat the first one, which pulls it down a little.

Catches from before the bot recorded this aren't counted. With only a few hundred casts, the numbers jump around a lot.

## Dynamic Pricing

This works out shop prices from how long you want the best gear to take. Click **Calculate Prices** to see them. Nothing in your shop changes until you click **Apply Recommendations**.

### Settings

- **Weeks to Earn Every Set:** 1 to 260. How long it takes to buy every set in turn, starting from zero.
- **Price For:** which players should reach that target. Your viewers are split into three equal groups by how much they fish: **Casual**, **Regular** and **Heavy**. Pricing for casual players gives lower prices.
- **Days of History:** how far back to look at how viewers fish, from 14 to 730 days. Choose a shorter time if your schedule or cooldowns changed recently.
- **Bonus Time:** the share of casts made during a frenzy or Boost Mode. Leave it empty to use what the bot recorded. Until it has 200 catches with that recorded, it uses 0%.
- **Bonus Luck:** your usual frenzy or Boost Mode multiplier. A frenzy's category isn't counted.

The bot remembers these when you calculate. **Update Item Prices** on the Shop Items tab uses them too, except for the weeks you type there.

### What history is used for

History only tells the bot how often people fish: streams per week, how many of them people attend, and casts per stream. Viewers who fished in only one stream are left out when there are others to go on.

Gold per cast comes from your current fish, accidents and repairs, so old catches made under different rules don't affect prices.

A break of more than 4 hours without casts starts a new stream. One that runs past midnight counts once.

### Weeks to earn each set

The table shows when casual, regular and heavy players finish each set, with your current prices and then the recommended ones. **Never** means casts don't earn anything with your current accident settings.

### Which items get a price

- Every enabled permanent item in your shop gets one, including your own. Bait, lures, limited-use and admin-only items are left alone.
- Items are sorted into sets by their current price within each slot. A set that covers few slots gets less time.
- If a slot has several items in one set, they're priced as alternatives, because players only need one.

### Before and after a reset

**Reset All User Data** deletes the history this page uses, so the bot saves how your viewers fish first. It uses the saved habits until there are 8 new streams, then switches to recent ones. **Save Viewer Habits** saves them yourself, for the number of days you last calculated with.

To start a new season with new prices:

1. Calculate prices and check the weeks for each set.
2. Make a backup.
3. Reset the user data.
4. Apply the new prices, so nobody's current gear changes price before the reset.

## What If

Try other accident chances or repair costs and see what would happen. Nothing changes for viewers: to keep the new values, enter them under **Fishing Admin → Manage Fish & Shop → Settings**.

- **Gold per Cast** shows what players earn, pay for repairs, lose to accidents and keep, without gear and after each set. The last column is what they keep with your current settings.
- **Weeks to Earn Every Set from Zero** compares your current settings with the new ones, at your current prices.

Both use the same sets, viewer habits and bonus time as **Dynamic Pricing**. With a repair multiplier of 0, gear can't be repaired, so the cost of buying it again counts as repairs.
