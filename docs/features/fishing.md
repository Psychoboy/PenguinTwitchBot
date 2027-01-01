# Fishing

Viewers cast a line, collect fish and earn gold for better gear. It has a shop, a collection book, tournaments and its own pages on your bot's website.

It works without setup: anyone can type `!fish`.

## Show catches on stream

In the [Overlay Editor](/features/overlay-editor), add the **Fishing** widget. Add **Fishing Tournaments** too if you want standings on screen. To test them, open **Fishing Admin → Manage Fish & Shop → Overlay & Frenzy** and click one of the test buttons.

## Commands

| Command | What it does |
|---|---|
| `!fish` | Casts once |
| `!fishstats` | Your gold, catches and best fish |
| `!fishgear` | What you're using |
| `!fishrepair` | Repairs your gear |
| `!fishdex` | Your collection. Add a fish's name to look it up. [People fish](#people-fish) are counted on their own lines |
| `!fishgoals` | Your [goals](#goals) and streak |
| `!fishfrenzy` | Shows the frenzy that's running |
| `!fishtourney` or `!blitz` | Shows the tournament that's running |

Moderators can also type:

| Command | What it does |
|---|---|
| `!fishfrenzy 10` | Starts a frenzy for that many minutes, with double luck. To choose the luck and a category, add them: `!fishfrenzy 10 3 Shark` |
| `!fishfrenzy stop` | Stops it |
| `!fishtourney quick 10` | Starts a tournament for that many minutes. Add a theme after them |

On the website, viewers can also cast, shop, change gear and see leaderboards. There's a help page for them at `/fishing/help` that uses your settings.

## How a catch works

- Each fish has a **rarity**: Common, Uncommon, Rare, Epic, Legendary or Mythical. It's set by how much gold the fish is worth.
- Each catch gets 1 to 3 **stars** and a random weight. Better stars and more weight mean more gold.
- **Gear** improves the odds. There's one slot each for rod, reel, line, hook, bait, lure, tackle box, net and special.
- Things can go wrong: lines snap, reels jam and gear gets lost. You set [how often](#settings).
- Sometimes a cast gets lucky. A **Double Catch** lands a second fish on the same cast, and it counts as a full catch. A **Predator** is a bigger fish that eats the one on the line, so the player reels in the bigger fish instead. Both are 1% by default, and some gear raises the chance.

## Manage it

Open **Fishing Admin → Manage Fish & Shop**.

### Fish Types

Add, change or turn off fish. For each you can set a weight, gold, categories such as `Shark`, a picture and its own catch sound. The rarity updates by itself when you change the gold.

### People Fish

Your moderators, VIPs and subscribers can be fish too, with their Twitch picture. Turn it on in the **People Fish** tab.

- **Roles:** each role has its own card: rarity, category, gold, weight, and how recently someone must have been seen in chat to count. Being in the chatter list counts as seen, even without sending a message. By default moderators are Mythical, VIPs Legendary and subscribers Epic. Moderators and VIPs share the **Mods & VIPs** category, and subscribers get **Subscribers**.
- **One fish per person:** someone with several roles is one fish, using the first role in **Role priority** that's turned on and that they meet. If a VIP hasn't been seen recently enough but is still a subscriber, they become a subscriber fish.
- **How often they're caught:** **Share of rarity** is the part of that rarity's catches that go to the role's people fish, 25% by default. The rest go to your other fish of that rarity. How often each rarity comes up doesn't change. Two exceptions: if a rarity has only people fish, they share all of it, and if the shares in one rarity add up to more than 100%, they're scaled down to fit and your other fish of that rarity can't be caught.
- **Keeping it current:** roles come from Twitch every hour, and pictures are checked every 24 hours. **Sync now** updates the fish right away from the roles the bot already has; it doesn't ask Twitch for roles. To pick up a VIP given or removed on Twitch before the next hourly check, click **Update Roles** on the [Viewers](/features/community) page, which updates people fish too. **Refresh avatars** downloads everyone's picture again. Someone who loses their role, opts out or gets banned has their fish turned off, not deleted, so their catches stay in everyone's history.
- **Who's left out:** the list shows everyone with a role and why someone isn't a fish: opted out, not seen recently, a bot, banned, or their role is turned off. Use **Opt out** for anyone who'd rather not be a fish.
- **Changing one person's fish:** edit it on the **Fish Types** tab like any other fish. Anything you change, such as the name, picture, rarity or gold, stays as you set it, and the sync leaves it alone. Each changed field shows **Reset**, and **Reset to defaults** puts everything back to the role settings and their Twitch picture.
- **A fish you already made for someone:** click **Link to person** on it. It becomes their people fish and keeps its name, picture, rarity, gold and catches. The tab suggests links when a fish has the same name as someone with a role, but names aren't proof, so check it's the right person. Link before turning People Fish on, or the sync makes them a second fish first (that one is turned off when you link).
- **Fish Dex:** people fish don't count toward the main species total. Each people category gets its own line, such as `Subscribers: 3/40`. In your own Dex Summary message, use `{people}` to show them.
- **Triggers:** catch triggers get `%fish_person_user_id%` and `%fish_person_role%`, so you can [run an action](/actions/game-triggers) when someone catches a moderator.

### Shop Items

| Setting | What it does |
|---|---|
| Boost types | Rarity, stars, weight, one fish, one category, extra catch or predator. An item can have up to three |
| Boost Amount | `0.05` is +5% |
| Limited Uses | Runs out after that many casts, like bait |
| Durability | Wears out and breaks, and can be repaired |
| Admin Only | Hidden from the shop, so you can give it as a prize |

**Generate Default Items** adds a balanced set. **Update Item Prices** works out prices from how many weeks you want the best gear to take. For more choices, use [Balance Analysis](#set-prices).

### Tournaments

**Quick / Blitz Tournament Launcher** starts one right away. Choose how long, the theme and whether to run a frenzy at the same time. Winners can be picked by:

- The largest or smallest fish
- The most valuable fish
- The most catches or the most total weight
- The average, or one particular fish

Add prizes in points, and extra gold if you like. **Save Default Template** keeps them for next time.

::: warning
With no prize rows, a tournament pays nothing.
:::

### Goals

Goals give viewers a reason to keep fishing. Open the **Goals** tab and click **Add Starter Goals**, or add your own, such as "Catch 5 Rare fish". Each goal renews every stream, every week, or once a season, and can pay gold, your normal [points](/features/points) or both. Use **Add Points Reward** once for each point type you want it to pay. Viewers see their progress on the leaderboard page or with `!fishgoals`, and the **Fishing** widget shows when someone finishes one.

- **Streaks** count how many streams in a row someone fished in. Missing a stream starts it over, and so does ending the season.
- **Channel goal** is one bar that everyone's catches fill together. When it's full it can stop, start again or raise the target, and it can start a frenzy. If a frenzy is already running, the new one waits for it. Turn it on here, then add the **Fishing Goal** widget in the [Overlay Editor](/features/overlay-editor).
- **Stream restarts:** if your stream drops and you're live again within 4 hours, it's still the same stream, so nothing renews and no streak breaks. You can change the hours.

Gold from goals isn't counted in [Balance Analysis](#check-the-balance), so keep the amounts small next to what fish are worth.

### Rewards & Automation

**Catch Reward Rules** give your normal [points](/features/points) for catches, separately from gold. For example, a flat bonus for Mythical fish only, or more for a first catch.

The three wizards here make actions for channel points or bits: several casts at once, a quick tournament, or a frenzy.

**Fishing Chat Messages** changes what the bot says. Clear a box to turn that message off.

### Settings

| Setting | Default | What it does |
|---|---|---|
| Online Only | Off | `!fish` only works while you're live |
| Normal Cooldown | 0 | Seconds between casts, in chat and on the website together |
| Tournament Cooldown | 0 | Used during a tournament instead |
| Boost Mode | Off | Makes rare fish more likely for everyone |
| Accident chances | 2% line, 0.05% rod | `1` means always |
| Lucky Casts | 1% each | Chance of a Double Catch or a Predator. Gear boosts are added on top, so `0.01` on an item is +1% |
| Repair Cost Multiplier | 0 | 0 means no repairs, so broken gear is gone |
| Rarity Gold Thresholds | | How much gold makes a fish Uncommon, Rare and so on |

At 0, the cooldown set for `!fish` under **Default Commands** is used instead.

### End a season

To give everyone a fresh start, open **Settings** and click **End Season & Reset**. You see the standings and name the season first. The top players stay on the leaderboard page under **Past Seasons**, where viewers can also see how they did themselves.

::: danger This resets everyone
It deletes everyone's catches, gold, gear and repair history for good. Fish and shop items stay. [Make a backup](/running/backups) first.

Nothing is deleted unless the standings were saved. The bot saves how often your viewers fish before it deletes anything, so it can still [suggest prices](#set-prices).
:::

### Players and Simulator

**Players** lets you give or take gold, and give items. **Simulator** runs up to 10,000 pretend casts with the gear you choose, so you can check prices before viewers do.

### Check the balance

**Fishing Admin → Balance Analysis** answers three questions from how your viewers really fish:

- Are players gaining or losing gold?
- How long until their next upgrade?
- Are the boards still moving?

It also counts how often Double Catches and Predators really happen.

If something needs changing, it suggests one thing to try. To see what other accident chances or repair costs would do first, use the **What If** tab. [How it decides](/reference/features/fishing/balance-analysis).

### Set prices

In **Balance Analysis → Dynamic Pricing**, choose how many weeks it should take to earn every set, and whether that's for your casual, regular or heavy players. **Calculate Prices** shows the new prices and how long each set would take. Nothing changes until you click **Apply Recommendations**.

Prices are based on how often your viewers really fish, and on your current fish, accidents and repairs. If you run a lot of frenzies, the bot counts those too. [All the settings](/reference/features/fishing/balance-analysis#dynamic-pricing).

## Use it in actions

Use the [Fishing step](/actions/game-sub-actions) for a channel point reward that casts five times at once. Other steps start a frenzy or tournament, or give a player an item. The [fishing triggers](/actions/game-triggers) run an action for a Legendary catch, a snapped line, a finished goal, the channel goal or a tournament win.

A Double Catch runs the catch triggers a second time, with `%fish_is_extra_catch%` set to `true`. After a Predator, `%fish_eaten_name%` names the fish that got eaten. To celebrate only those catches, choose them under **Lucky Cast Filter** on the **Fish Caught** trigger.

If you made your own `!fish` action before this was built in, turn one of them off so each cast doesn't count twice.

## Fish pictures

Upload a picture and a sound on each fish, up to the [upload limit](/running/network#upload-limits). If you copied files into the folder yourself, or pictures load slowly, open **Fishing Admin → Manage Images** and click **Process All Images** to make smaller versions. If two files share a name, such as `sunfish.jpg` and `sunfish.webp`, the newest one is used.
