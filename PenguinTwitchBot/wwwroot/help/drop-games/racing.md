# Racing & Destruction Derby Minigame

The **Racing Minigame** turns the outer border, screen edges, or an arena bowl of your stream into an interactive raceway or demolition derby where viewers compete in mass-start lobbies, multi-heat tournaments, or solo hot-lap time trials!

## Enable the Game

Racing is **off by default**. Turn on **Enable Racing** at the top of `/games/racing` and click **Save All Settings** before opening lobbies or accepting `!race` / `!timetrial` commands. Disabling the game prevents new joins and clears any queued race sessions.

---

## Game Modes

### 1. Grand Prix (`GrandPrix`)
- **Open Lobby Countdown**: When a race starts (either manually, via sub-action, or automatically when a viewer types `!race`), a lobby countdown timer opens (`LobbyDurationSeconds`, default `45s`).
- **Grid Lineup**: Viewers join by typing `!race [emote]` (or aliases `!racing`, `!kart`, `!grandprix`) in chat. Each racer appears in the starting grid with their Twitch username color and custom emote or theme kart. Grid places are shuffled when the race starts, so joining early or late makes no difference.
- **Green Flag & Laps**: Once the lobby timer expires (or a moderator runs `!race launch` / `!race go`), the starting lights count down and all racers launch simultaneously for the configured number of laps (`TotalLaps`, default `3`).
- **Photo Finish & Podium**: Final placements (`1st`, `2nd`, `3rd`, etc.) and lap times are determined on the overlay and reported back to the bot to score each racer and fire triggers.

### 2. Last Kart Elimination (`Elimination`)
- **Lap-by-Lap Elimination**: Works like Grand Prix, except at the end of every lap, the racer in **last place** is eliminated from the track until only the top finishers remain!

### 3. Destruction Derby (`DestructionDerby`)
- **Full-Contact Crash Arena**: Instead of racing laps around a circuit, karts battle inside an arena (best paired with the **Derby Bowl** track layout).
- **Vehicle Health & Knockouts**: Every kart starts with `100 HP`. High-speed collisions inflict damage based on relative impact speed, spawning sparks, smoke, fire, and debris particles.
- **Totaled Karts & Final Standings**: When a kart reaches `0 HP`, it is **totaled** (`%IsTotaled% = True`), crediting the attacker with a knockout (`%KnockoutCount%`) and firing the **Destruction Derby Knockout** trigger. The last surviving kart (or highest HP remaining when the match timer expires) wins 1st place!

### 4. Multi-Heat Tournaments (Automatic Bracket Mode)
- Whenever more viewers join the lobby than can fit on the track at once (`MaxRacersPerHeat`, default `12`), the bot automatically organizes a **Multi-Heat Tournament**:
  1. Entrants are divided evenly across qualifying heats (e.g., *Heat 1 of 3*, *Heat 2 of 3*, *Heat 3 of 3*).
  2. The top finishers (or top survivors in Destruction Derby) from each qualifying heat advance to the **Championship Final**.
  3. Placement triggers fire during the Championship Final, and `%IsTournamentFinal%` is set to `True`. Racers who do not qualify get a **Race End** trigger with the participation score when their heat finishes, with `%HeatEliminated%` set to `True`. Use it in a Logic If/Else step if an automation should only run for final results.

### 5. Solo Time Trial (`!timetrial` / `!tt`)
- Viewers can run a solo 1-lap hot-lap time trial anytime no mass-start lobby or race is active.
- Fires the **Racing Time Trial Complete** (`Racing.TimeTrialComplete`) trigger under the `timetrial` command with `%LapTime%` and `%WreckCount%`.

---

## Track Layouts

1. **Perimeter Ring (`Perimeter`)**: Follows all 4 outer edges of your 1920x1080 stream canvas so the center of your gameplay remains completely unobstructed.
2. **Edge Strip Oval (`EdgeOval`)**: A compact stadium oval along a single screen edge (`Bottom`, `Top`, `Left`, or `Right`).
3. **Figure-8 Intersection (`Figure8`)**: A crisscrossing circuit with a center intersection where leading and trailing karts can collide!
4. **Drag / Sprint Strip (`DragStrip`)**: A straight run along the top or bottom of the screen. Karts start on the left, cross to the right and begin each new lap from the left again. The finish line is at the right end.
5. **Derby Bowl (`DerbyBowl`)**: A circular demolition arena with outer containment walls designed for **Destruction Derby** mode.

---

## Following the Race

- **Position Numbers**: Each kart carries its current place, with gold, silver and bronze for the top three.
- **Names**: Names sit beside the track with a line to their kart. When karts bunch up, some names hide briefly. The top three, anyone who just crashed and the racer about to be eliminated take priority.
- **Kart Colors**: Karts use the viewer's chat color. If two racers' colors are too close or too dark, one gets a different color, which is also used on the leaderboard.
- **Leaderboard**: Shows the lap, the race time and the leading racers with their color, emote, place changes, health and knockouts. In Elimination, the racer in last place is always listed and highlighted in red, unless you show only one racer.
- **Leaderboard Position**: On the track settings tab, pick a corner, a side, the top center (default) or the bottom center so it doesn't cover your camera. It moves inward when the track is in the way. **Hidden** removes it, along with the lap counter and the Time Trial timer.
- **Racers on Leaderboard**: Choose 1 to 12 racers (default 6). Fewer racers cover less of your stream.
- **Start Protection**: Karts can't be damaged in the first 2 seconds.

Karts are drawn larger than the track width setting suggests, and the track widens to match. Lower **Track Road Width** if it covers too much of your gameplay.

---

## Physics & Track Hazards

- **Drafting / Slipstream Boost**: Karts trailing closely behind another racer gain an aerodynamic speed burst to set up overtakes.
- **Rubber-Banding**: Optional catch-up assistance (`RubberBandStrength`) keeps packs tight for exciting photo finishes.
- **Vehicle Bumping & Spinouts**: Karts trading paint can bump rivals wide or trigger brief spinouts.
- **Track Debris & Oil Slicks**: Optional oil slicks/bananas (`EnableDebrisHazards`, `DebrisDensity`) cause karts that hit them to spin out, incrementing `%WreckCount%`.

---

## Session Queueing

Just like Parachute Drop and Plinko, **Racing sessions automatically queue** if a new race session is triggered (via the `Start Race Lobby` sub-action, `!race start`, or `!race derby`) while a lobby or race is already in progress:
- Queued sessions preserve their requested lobby duration, theme override, game mode, track layout, and lap count.
- Once the active race (or tournament final) finishes and completes its podium celebration, the next queued race lobby opens automatically.
- Stopping a race via `!race stop`, `!race cancel`, or the dashboard **Force Stop** button clears all queued sessions and ends the active race immediately. Running the `Stop Race Session` sub-action ends the active race immediately and optionally clears queued race sessions based on its **Clear Queued Sessions** (`ClearQueue`) setting.

---

## Chat Commands

### Viewer Commands
| Command | Description |
| :--- | :--- |
| `!race` (aliases: `!racing`, `!kart`, `!grandprix`) | Joins the open race lobby (or auto-starts a lobby if **Auto-Start Lobby on `!race`** is enabled). |
| `!race <emote>` | Joins the race using a specific Twitch, 7TV, BTTV, or FFZ emote as your kart driver. |
| `!timetrial [emote]` (alias: `!tt`) | Runs a solo 1-lap hot-lap time trial when no mass race is active. |

### Moderator / Streamer Commands
| Command | Description |
| :--- | :--- |
| `!race start [seconds]` | Opens a new race lobby (or queues one if a race is already active) with an optional custom lobby countdown duration. |
| `!race derby [seconds]` or `!race start derby [seconds]` | Opens (or queues) a **Destruction Derby** lobby on the **Derby Bowl** arena track. |
| `!race launch` or `!race go` | Ends the open lobby countdown early and launches the green flag immediately. |
| `!race stop` or `!race cancel` | Immediately stops the active lobby/race and clears any queued race sessions. |

---

## Score & Outcome Automations

- **Placement Score**: Racing does not pay points itself, like every other overlay game. Set the score for **1st Place**, **2nd Place**, **3rd Place**, **Participation** and the **Derby Knockout Bonus** on the **Score & Audio** tab. Each racer's total is passed to triggers as `%Score%` (`%PointsAwarded%` still works as an older name).
- **Paying Points**: The default Outcome Automation for **Race End** adds `%Score%` points when the score is above 0, because Race End fires once for every racer. Win, Podium and Knockout fire too, so only add points there if you want an extra bonus.
- **Outcome Automations Wizard**: At the bottom of `/games/racing`, you can configure one-click automated actions (such as chat announcements, sound effects, or extra point bonuses) for both **Mass Race & Derby Outcomes (`!race`)** and **Solo Time Trial Outcomes (`!timetrial`)**.
- **Trigger Filters**: When attaching actions to Racing triggers (`Racing Win`, `Racing Podium`, `Racing - Racer Finished`, `Racing - Race Match Concluded`, `Racing - Destruction Derby Knockout`, `Racing Collision / Wreck`), you can filter by:
  - **Placements** (e.g., `1` or `1,2,3`)
  - **Game Mode** (`GrandPrix`, `Elimination`, `DestructionDerby`)
  - **Track Type** (`Perimeter`, `EdgeOval`, `Figure8`, `DragStrip`, `DerbyBowl`)
  - **Minimum Knockouts** (e.g., at least `2` KOs)
  - **Tournament Final Only** (only fire on the Championship Final heat)
