# Steps for games and fishing

The [action](/actions/) steps that run the [minigames](/guides/games) and fishing. For everything else, see [Steps](/actions/sub-actions).

Minigame steps need **Drop Games** turned on, and the game's widget in your overlay. Fishing steps need **Fishing**. Both are under **Configuration → Bot Settings**.

You don't need these to let viewers play: the games have their own commands. Use them to start a round from a channel point reward, a raid or a [Stream Deck button](/guides/stream-deck).

## Minigames

### Balloon Ascent

Releases a viewer's character or emote with a floating balloon on the Balloon Ascent overlay minigame.

| Setting | Default | Notes |
|---|---|---|
| Player Username | `%User%` | Username displayed on the balloon ascent. Defaults to `%User%`. |
| Emote / Character Image | `%Args%` | Emote code, `%EmoteUrl%`, image URL, or `%Args%`. Leave blank to fall back to the theme's default character. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Balloon Hazards

Spawns interactive hazards (nudging droplets, slamming anvils, wind gusts, or popping darts) on the Balloon Ascent overlay.

| Setting | Default | Notes |
|---|---|---|
| Hazard Type | Nudge Droplet (Light push down & tilt, 0% pop) | Nudge = playful bounce/push, HeavyPush = heavy anvil slam, WindGust = horizontal wind, DartPop = sharp pop **Choices:** Nudge Droplet (Light push down & tilt, 0% pop), Heavy Push Anvil (Heavy downward slam, 0% pop), Wind Gust (Horizontal jetstream drift, 0% pop), Sharp Dart (Pops balloon into free-fall), Random Hazard Mix |
| Hazard Count | `6` | Number of hazard projectiles to spawn (1 - 25). |
| Trajectory Pattern | Top Rain (Falls from top across screen) | How projectiles fall from the sky. **Choices:** Top Rain (Falls from top across screen), Targeted (Aimed at active balloon), Side Wind (Streams in horizontally) |
| Speed Preset | Normal Speed | **Choices:** Normal Speed, Slow, Fast, Hyper |
| Size Preset | Medium | **Choices:** Medium, Small, Large, Giant |
| Custom Emote / Media |  | Twitch emote code, image URL, or comma-separated pool (e.g. 'sptvAnvil, PogChamp'). Leave blank for default. |
| Target Player Username |  | Specify a username to target with 'Targeted' pattern, or `%User%`. Leave blank to target any active balloon. |

### Curling / Shuffleboard Slide

Delivers a stone or puck down the ice/runway on the Curling / Shuffleboard overlay minigame.

| Setting | Default | Notes |
|---|---|---|
| Player Username | `%User%` | Username displayed on the curling stone. Defaults to `%User%`. |
| Launch Power (1-100) |  | Delivery power between 1 and 100, or variable like `%Power%`. Leave blank for random calibrated power. |
| Emote / Decal Image | `%Args%` | Emote code, `%EmoteUrl%`, image URL, or `%Args%`. Leave blank to fall back to the chatter's avatar. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Golf Chip & Putt Shot

Strikes a golf ball onto the putting green on the Golf Chip & Putt overlay minigame.

| Setting | Default | Notes |
|---|---|---|
| Player Username | `%User%` | Username displayed on the golf ball. Defaults to `%User%`. |
| Swing Power (1-100) |  | Swing/putt power between 1 and 100, or variable like `%Power%`. Leave blank for random calibrated power. |
| Emote / Ball Decal | `%Args%` | Emote code, `%EmoteUrl%`, image URL, or `%Args%`. Leave blank to use default golf ball art. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Join Race / Solo Time Trial

Enters a viewer into the active Race lobby or triggers a Solo Time Trial on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Username | `%User%` | Viewer username to enter into the race. Supports variables like `%User%` or `%TargetUser%`. |
| Entry Mode | Auto (Join Open Lobby or Solo Time Trial) | Choose whether to join an open lobby, run a solo time trial, or automatically join a lobby when open and fall back to solo time trial. **Choices:** Auto (Join Open Lobby or Solo Time Trial), Join / Open Multiplayer Race Lobby, Solo Time Trial |
| Emote / Vehicle Decal | `%Args%` | Optional Twitch/7TV/BTTV/FFZ emote name, image URL, or `%Args%` for the racer's vehicle decal. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Join Platforms Roulette

Puts a viewer on a platform in the open Platforms Roulette round. A round opens first if none is open and auto start is on.

| Setting | Default | Notes |
|---|---|---|
| Username | `%User%` | Viewer to put on a platform. Supports variables like `%User%`. |
| Platform and Emote (Optional) | `%Args%` | Same as typing after `!platform`: a platform number, an emote, or both (for example `3 Kappa`). |

### Parachute Drop

Drops a viewer's character or emote onto the Parachute Drop overlay minigame.

| Setting | Default | Notes |
|---|---|---|
| Player Username | `%User%` | Username displayed on the parachute drop. Defaults to `%User%`. |
| Emote / Character Image | `%Args%` | Emote code, `%EmoteUrl%`, image URL, or `%Args%`. Leave blank or use `%Args%` to fall back to the theme's default character when no emote is provided. Warning: Direct image URLs are allowed—avoid blindly passing raw unvalidated URLs from untrusted external triggers. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Parachute Droplets

Spawns interactive droplets with configurable size and speed that collide with and alter the trajectory of parachuting characters.

| Setting | Default | Notes |
|---|---|---|
| Droplet Count | `5` | Number of droplets to launch (1 to 30). |
| Droplet Size | Medium (Standard) | Larger droplets have a bigger collision radius and push parachuters further. **Choices:** Small (Light nudge), Medium (Standard), Large (Heavy bump), Giant (Massive knockback), Random (Default Channel Pool), Random: Small & Medium, Random: Medium & Large, Random: Large & Giant, Random: All Sizes |
| Droplet Speed | Normal (1.0x) | Faster droplets move quickly and transfer higher momentum on impact. **Choices:** Slow (0.6x), Normal (1.0x), Fast (1.6x), Hyper (2.2x), Random Mix |
| Spawn Pattern | Top Rain (Falls from sky) | How droplets enter the screen and intercept parachuting characters. **Choices:** Targeted (Aimed toward active parachutists), Top Rain (Falls from sky), Side Wind (Diagonal crosswind barrage), Fountain (Arcs upward from sides) |
| Knockback Force Multiplier | `1` | Scales how strongly droplets deflect parachuting characters (1.0 = normal). 0.1 to 5 |
| Custom Droplet Emote / Image |  | Emote code, `%EmoteUrl%`, `%Args%`, or image URL. Leave blank to use the seasonal theme's droplet sprite. Warning: Direct image URLs are allowed—avoid blindly passing raw unvalidated URLs from untrusted external triggers. |

### Parachute Sky Rockets

Fires interactive fireworks rockets into the sky in the Parachute minigame to push parachutists or destroy their parachute on direct hit.

| Setting | Default | Notes |
|---|---|---|
| Rocket Count | `1` | Number of rockets to launch (1 to 10). |
| Launch Pattern | Targeted (Aims at the active or specified player) | Pattern used to launch rockets into the sky. **Choices:** Targeted (Aims at the active or specified player), Random (Unpredictable upward burst), Barrage (Fan spread covering the sky) |
| Target Username |  | Username or variable like {User} or {Target}. Leave blank to target the currently falling player. |
| Canopy Kill Chance (%) | `100` | Chance that a direct hit on the canopy pops/burns the parachute into free fall (0 - 100%). 0 to 100 |
| Knockback Force Multiplier | `1` | Scales explosion deflection force (1.0 = normal). 0.1 to 5 |
| Crash Landing Outcome | Default (Use Parachute Game Setting) | Scoring behavior if a player's parachute is destroyed and they crash land. **Choices:** Default (Use Parachute Game Setting), Preserve Score (Award points based on crash landing spot), Zero Score (0 points on crash landing), Half Score (50% penalty on crash landing) |

### Plinko Bounce

Drops a viewer's character or emote token into the Plinko Bounce overlay minigame.

| Setting | Default | Notes |
|---|---|---|
| Player Username | `%User%` | Username displayed on the Plinko token. Defaults to `%User%`. |
| Emote / Token Image | `%Args%` | Emote code, `%EmoteUrl%`, image URL, or `%Args%`. Leave blank or use `%Args%` to fall back to the theme's default character when no emote is provided. Warning: Direct image URLs are allowed—avoid blindly passing raw unvalidated URLs from untrusted external triggers. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Starship Show Event Widget

Keeps the large Starship Expedition event widget visible for a period.

| Setting | Default | Notes |
|---|---|---|
| Show Duration (Seconds) | `30` | 1-3600 seconds. The event widget hides again when this expires. Supports variables. |

### Starship Show Status Widget

Keeps the Starship Expedition status widget visible for a period, even while the voyage is cruising.

| Setting | Default | Notes |
|---|---|---|
| Show Duration (Seconds) | `30` | 1-3600 seconds. If the voyage is still cruising afterwards, the widget fades out again. Supports variables. |

### Start Balloon Session

Starts a timed Balloon Ascent session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Session Duration (Seconds) | `100` | Duration of the Balloon Ascent round in seconds (e.g. 100). Leave blank to use saved game settings. Supports `%variables%`. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Start Curling Session

Starts a timed Curling / Shuffleboard session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Session Duration (Seconds) | `100` | Duration of the Curling round in seconds (e.g. 100). Leave blank to use saved game settings. Supports `%variables%`. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Start Golf Session

Starts a timed Golf (Chip & Putt) session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Session Duration (Seconds) | `100` | Duration of the Golf round in seconds (e.g. 100). Leave blank to use saved game settings. Supports `%variables%`. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Start Parachute Session

Starts a timed Parachute Drop session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Session Duration (Seconds) | `100` | Duration of the Parachute Drop round in seconds (e.g. 100). Leave blank to use saved game settings. Supports `%variables%`. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Start Platforms Roulette Round

Opens a Platforms Roulette round for joining.

| Setting | Default | Notes |
|---|---|---|
| Join Time (Seconds) |  | How long joining stays open. Leave blank to use the saved game settings. Supports `%variables%`. |
| Theme Override | Use Active Game Theme | Optional theme for this round. |

### Start Plinko Session

Starts a timed Plinko Bounce session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Session Duration (Seconds) | `100` | Duration of the Plinko Bounce round in seconds (e.g. 100). Leave blank to use saved game settings. Supports `%variables%`. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Start Race Lobby

Opens a Racing or Destruction Derby lobby on the overlay with configurable mode, track, laps, and lobby duration.

| Setting | Default | Notes |
|---|---|---|
| Race Mode |  | Select the racing mode or leave default to use saved game settings. Supports `%variables%`. **Choices:** Default (Use Saved Game Settings), Grand Prix (Standard Lap Race), Elimination (Last-Place Knockout), Destruction Derby (Arena Survival) |
| Track Layout |  | Select the track layout or leave default to use saved game settings. **Choices:** Default (Use Saved Game Settings), Perimeter Circuit (Full Screen Border), Classic Oval Speedway, Figure-8 Crossover, Sprint Drag Strip, Destruction Derby Arena Bowl |
| Total Laps Override |  | Number of laps (1 - 10) for Grand Prix / Elimination. Leave blank to use saved game settings. Supports `%variables%`. |
| Lobby Countdown Duration (Seconds) |  | How long the race lobby stays open for !join before launching (e.g. 45). Leave blank to use saved game settings. |
| Theme Override |  | Leave on the default to use the game's own theme |

### Start Starship Expedition

Starts a Starship Expedition using saved game settings or optional custom overrides.

| Setting | Default | Notes |
|---|---|---|
| Leg Count Override |  | Number of voyage legs (e.g. 3 - 10). Leave blank to use saved Starship Expedition settings. Supports `%variables%`. |
| Min Event Interval Minutes |  | Minimum minutes between expedition events. Leave blank to use saved game settings. |
| Max Event Interval Minutes |  | Maximum minutes between expedition events. Leave blank to use saved game settings. |
| Random Seed Override |  | Optional integer seed for deterministic voyage generation. Leave blank for random. |

### Stop All Minigame Sessions

Stops active timed sessions and clears queues across Parachute, Plinko, Balloon, Curling, Golf, Racing, and Platforms Roulette (or a selected game).

| Setting | Default | Notes |
|---|---|---|
| Minigame | Balloon Ascent (!balloon) | **Choices:** Parachute Drop (!drop), Plinko Bounce (!plinko), Balloon Ascent (!balloon), Curling / Shuffleboard (!curl), Golf Chip & Putt (!golf), Racing (!race), Platforms Roulette (!platform), All Minigames |

### Stop Balloon Session

Stops the active Balloon Ascent session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Clear Queued Sessions | On | Also cancel any queued Balloon Ascent sessions waiting to start. |

### Stop Curling Session

Stops the active Curling / Shuffleboard session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Clear Queued Sessions | On | Also cancel any queued Curling sessions waiting to start. |

### Stop Golf Session

Stops the active Golf (Chip & Putt) session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Clear Queued Sessions | On | Also cancel any queued Golf sessions waiting to start. |

### Stop Parachute Session

Stops the active Parachute Drop session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Clear Queued Sessions | On | Also cancel any queued Parachute Drop sessions waiting to start. |

### Stop Platforms Roulette Round

Stops the Platforms Roulette round without scoring it.

| Setting | Default | Notes |
|---|---|---|
| Clear Queued Rounds | On | Also cancel any queued Platforms Roulette rounds. |

### Stop Plinko Session

Stops the active Plinko Bounce session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Clear Queued Sessions | On | Also cancel any queued Plinko sessions waiting to start. |

### Stop Race Session

Stops the active Racing / Destruction Derby session on the overlay.

| Setting | Default | Notes |
|---|---|---|
| Clear Queued Races | On | Also cancel any queued race sessions waiting to start. |

### Stop Starship Expedition

Stops the currently active Starship Expedition.

### UFO Claw Machine

Show, hide, grab, or manage viewer entries in the UFO Claw Machine.

| Setting | Default | Notes |
|---|---|---|
| Operation | Grab from current pool | **Choices:** Grab from current pool, Show selected pool on overlay, Hide overlay, Open fresh viewer entries, Close viewer entries, Reset removed winners |
| Pool Mode | Prize set | Only for Show. **Choices:** Prize set, Viewer entries |
| Prize Set |  | Only for showing a prize set. Choose one, or enter its ID. Supports `%variables%`. |

## Fishing

### Fishing

Perform fishing attempts with chance to catch different fish.

| Setting | Default | Notes |
|---|---|---|
| Fishing Attempts | `1` | Number of fishing attempts (1-15) or a variable (e.g., `%attempts%`). |
| Wait for Cast Reveal | On | When a registered overlay with the secure key is connected, rewards and triggers automatically sync per catch as each fish is displayed. Enable this to also add a fallback cast delay when no registered overlay is connected. |

### Fishing - Modify Fish / Shop Item

Modify a fish or fishing shop item's attributes, gold/cost, modifiers, enabled state, and rarity.

| Setting | Default | Notes |
|---|---|---|
| Target Type | Fish | Select whether you want to modify a fish or a fishing shop item. **Choices:** Fish, Fishing Shop Item |
| Fish to Modify | Required | Select a fish from the list or enter a name, ID, or variable (e.g. `%fish_type%` or `%fish_type_id%`). |
| New Fish Name |  | Optional. Leave blank to keep current name. Variables supported. |
| New Base Gold |  | Optional. Leave blank to keep current gold. Accepts numbers or variables like `%gold%`. |
| Rarity Setting | Keep Current (Do not change rarity) | **Choices:** Keep Current (Do not change rarity), Auto (Calculate from Gold based on threshold rules), Manual (Set explicit rarity) |
| Fish Enabled State | Keep Current (No change) | Control whether the fish is enabled, disabled, or kept unchanged. **Choices:** Keep Current (No change), Enable Fish, Disable Fish, Toggle Enabled State |

### Fishing Frenzy / Hotspot

Start or stop a timed stream-wide Fishing Frenzy or Category Hotspot.

| Setting | Default | Notes |
|---|---|---|
| Action | Start | **Choices:** Start, Stop |
| Event Name | `Fishing Frenzy` | Shown on the overlay banner and in chat (e.g., Golden Hour Frenzy, Saltwater Hotspot). |
| Duration (minutes) | `10` | 1 to 180 |
| Rarity Multiplier | `2` | Multiplier applied to non-Common rarities (e.g., 1.5 or 2.0). |
| Target Category |  | Leave blank for all fish, or enter a category like Salt Water, Fresh Water, Junk, Mythical. |
| Category Attraction (0.0 - 0.85) | `0.5` | When Target Category is set, chance to attract fish from that category (0.5 = 50%). |
| Announce in Chat | On |  |

### Fishing Give Item To Player

Give a fishing item directly to a specific player.

| Setting | Default | Notes |
|---|---|---|
| Target User | `%userid%` | Who should receive the item: a user ID variable like `%userid%`, id:&lt;user id>, or a username. |
| Fishing Item | Required |  |

### Fishing Quick Tournament

Launch a Quick / Blitz downtime fishing tournament using your multi-point payout template.

| Setting | Default | Notes |
|---|---|---|
| Fish Category / Pool | Random | **Choices:** Random, AllFish |
| Scoring Mode | Random | **Choices:** Random, Largest, Smallest, MostValuable, MostCatches, TotalWeight, Average |
| Custom Name |  | Leave blank to auto-name (Blitz &lt;=15m, Derby 16-45m, Tournament >45m). Supports `%variables%`. |
| Duration (minutes) | `10` | 1–15m = Blitz, 16–45m = Derby, 46–240m = Tournament. 1 to 240 |
| Pair with Fishing Frenzy | On | Automatically activates a matching Fishing Frenzy for the duration of the tournament. |
| Frenzy Rarity Multiplier | `1.75` |  |
| Announce in Chat | On |  |

### Fishing Tournament Eligible Catch

Checks whether the current fish catch matches any active tournament eligible fish and exposes match variables.

| Setting | Default | Notes |
|---|---|---|
| Require Qualifying Position | Off | When enabled, only tournaments where the current user is in a reward-qualifying rank will match. |
| Qualifying Max Place Override | `0` | 0 = use tournament reward rule placements. Values above 0 override qualifying cutoff (e.g. 3 means top 3). |

**Fishing Tournament Start** and **Fishing Tournament End** are being removed. Use **Fishing Quick Tournament** instead.
