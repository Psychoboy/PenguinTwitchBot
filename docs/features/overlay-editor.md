# Overlay editor and widgets

Arrange everything the bot shows on stream in one place, and add it to OBS as one browser source. To get your first layout on screen, follow [Alerts and overlays in OBS](/guides/alerts).

Open **Overlays & OBS → Overlay Editor**.

## Layouts

A layout is one arrangement of widgets. Most people need one. Make more if scenes need different things, such as chat only on your "Just Chatting" scene.

- **+** next to **Layouts** adds one. The buttons on each layout set it as default, duplicate it or delete it.
- **Canvas Width** and **Canvas Height** should match your stream, usually `1920` × `1080`. Give the OBS browser source the same size.
- **Copy OBS Browser Source URL** copies the address of the layout you're editing. An address without a layout name shows the default one.

## Arrange widgets

| To | Do this |
|---|---|
| Add one | **Add Widget**, then choose it |
| Move or resize | Drag it, or drag its corners |
| Put one in front | Drag it up or down in the **Widgets** list |
| Hide it for now | Use its eye button, or turn off **Enabled** |
| Stop moving it by accident | Use its lock button |
| Line things up | Turn on the grid, or use the center and **Fit to canvas** buttons |

Click **Save** when you're done. OBS picks up the change by itself. **Preview** opens the layout in your browser.

::: tip Fill the canvas
Alerts, Clips, Fireworks, the wheel and the overlay games are made to cover the whole canvas. They're see-through until something happens, so they can lie on top of each other.
:::

## Keep the address private

The address contains a key. Anyone who has it can load your overlay. If it was shown on stream, click **Regenerate overlay security key** and paste the new address into every OBS source that uses it.

## Widgets

Every widget also has its own address, if you'd rather add it to OBS by itself. See [all overlay addresses](/reference/overlays).

### Alerts

Shows the pictures, videos, text and sounds from [Alert](/actions/sub-actions#alert) steps. Alerts wait for each other, so ten subs at once play one after the other.

**Alert channel** lets you have two Alerts widgets that show different things. Give the widget a channel name, such as `small`, and type the same name in the Alert step. Alerts without a channel go to widgets without one.

### Chat

Shows your chat with badges and emotes, including 7TV, BetterTTV and FrankerFaceZ. Messages you delete, and messages from people you ban, disappear.

| Setting | What it does |
|---|---|
| Direction | Stacked, or sliding in from the side like a ticker |
| Align | Whether new messages appear at the top or bottom |
| Max messages | How many to keep on screen |
| Message timeout (s) | Removes messages after this long. `0` keeps them |
| Hide commands | Leaves out messages that start with `!` |
| Ignored users | Names to leave out, with commas between. **Add common bots** fills in the usual ones |
| Colors, font, size, weight, badge size | How it looks |

### Clips

Plays Twitch clips for [shoutouts](/features/shoutouts) and for `!watch`. `!stop` stops one. Change how it looks in **Viewers → Auto Shoutouts → Settings & Clip Theme**.

### Counters

Shows one or more [counters](/actions/counters), or the death count for the game you're playing. Click **Add Counter** for each, and give it a label. It updates by itself.

### Credits

Shows your [stream credits](/features/credits). Choose a profile, and whether it starts by itself or waits to be told.

### Fireworks

Launches fireworks from [Fireworks](/actions/sub-actions#fireworks) steps. **Test Fire** sends one now.

| Setting | What it does |
|---|---|
| Shell type, Shell size, Scale factor | What the fireworks look like. A step can choose its own |
| Mute fireworks sounds | No sound |
| Auto launch | Keeps launching by itself, for a celebration scene |
| Quality mode, Force low-end runtime mode | Lower these if OBS struggles |
| Long exposure | Leaves longer trails |
| Override global queue cap | Its own limit on how many bursts can wait |
| Min launch gap (ms) | The shortest time between bursts, for old-style fireworks actions |

#### Fireworks Queue

**Overlays & OBS → Fireworks Queue** shows what's waiting on each overlay.

- Click a show to cancel it, or clear one widget or all of them. A burst that's already in the air finishes.
- **Default per-widget pending-burst cap**, 250 at first, protects OBS when someone triggers hundreds. Extra bursts are dropped and counted as **Rejected**.
- **Offline** means that overlay isn't open in OBS or a browser.

### Fishing and Fishing Tournaments

**Fishing** shows each catch with the fish, its weight and stars. **Fishing Tournaments** shows the standings and time left. **Fishing Goal** shows the channel goal. See [Fishing](/features/fishing).

### Games

**Parachute Drop, Plinko Bounce, Balloon Ascent, Golf, Racing, Platforms Roulette, UFO Claw, Wheel** and the two **Starship Expedition** widgets show those [games](/guides/games). Their settings are on each game's page. **Game Night** shows the standings of a [game night](/guides/games#run-a-game-night).

### Poll and Prediction

**Poll** and **Prediction** show your Twitch poll or prediction while it runs, with bars that move as votes come in. When it ends they show the result for a moment, then hide. Start and end them on Twitch as usual.

::: info
Twitch only offers polls and predictions to Affiliates and Partners.
:::

Start with one of the looks (**Twitch**, **Minimal**, **Neon** or **Glass**), then change what you like. The widget in the editor shows an example, and **Preview** switches it between voting, locked, the result and cancelled.

**Test on stream** plays a 20-second example on your overlay. Save first, since it uses your saved settings. It doesn't run any actions. **Options in the example** sets how many choices both of them show, such as 2 for head to head or 10 for a long prediction.

A new widget is tall enough for the most options Twitch allows: 5 for a poll and 10 for a prediction. With fewer, the card only takes the space it needs, and **Position in the widget** decides whether it grows down from the top, up from the bottom or out from the center. If you make the widget smaller or the text bigger, everything shrinks to fit.

| Setting | What it does |
|---|---|
| Head to head with two options | With exactly two options, both share one bar and push against each other. Turn off to always use separate bars |
| Position in the widget | Where the card sits. It shrinks by itself if it doesn't fit |
| Use Twitch's blue and pink | Turn off to use your own bar colors for predictions |
| What to show | Title, numbers, percentages, total, countdown and time bar. Predictions also have people and payout ratio |
| Bar movement, Bar style | How long the bars take to move, and whether they spring |
| Show the result for | How long the result stays |
| Hide after locking | Hides a locked prediction after this many seconds, 15 at first. It comes back when you choose the outcome, however much later that is. `0` keeps it on screen |
| Texts | Your own words for each moment. Leave one empty for the standard text |

To play a sound or send a message when something happens, use the [poll and prediction triggers](/actions/triggers#polls-and-predictions).

### Timer

Shows a [stream timer](/features/stream-timer).

| Setting | What it does |
|---|---|
| Timer | Which timer to show |
| Format | `mm:ss`, `hh:mm:ss`, days (`3d 04:05:06`), seconds only, or automatic. Days are left out during the last 24 hours |
| Prefix, Suffix | Text around it, such as `Back in ` |
| Text at zero | Shown instead of the time when a countdown ends, such as `Happy New Year!`. It stays until you stop, reset or restart the timer. Prefix and suffix aren't added |
| Show tenths of a second | For speedruns |
| Hide when stopped, Hide when stopped at zero | Hides it when it isn't needed |
| Font, colors, shadow, spacing, padding, radius | How it looks |
