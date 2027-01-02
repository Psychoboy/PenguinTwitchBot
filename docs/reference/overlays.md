# Overlay addresses

Most people only need one: the overlay you arrange in the [Overlay Editor](/guides/alerts). Use the others if you'd like a separate browser source in OBS for one thing.

Put your bot's address in front, such as `http://localhost:5000/alerts.html`.

::: tip Copy the address from the dashboard
**Copy OBS Browser Source URL** in the editor and **Open Overlay** on a game's page add your overlay key (`?key=…`) for you. Games need it to report results back to the bot, and polls and predictions need it to show one that's already running when OBS loads.
:::

| Overlay | Address | Recommended Size | Description |
|---------|-----|------------------|-------------|
| **Unified Overlay Compositor** | `/overlay.html` | `1920×1080` (or canvas size) | Renders all widgets positioned in your **Overlay Editor** layout over a shared WebSocket connection. |
| **Alerts** | `/alerts.html` | `1920×1080` | Displays follow, sub, raid, cheer, and custom action alerts with images, video, sounds, text animations, and emote walls. |
| **Fireworks** | `/fireworks.html` | `1920×1080` | Launches customizable particle firework bursts over your stream when triggered by actions. |
| **Emote Effects** | `/emotes.html` | `1920×1080` | Chat emotes, emote commands, combos and seasonal hats. See [Emote effects](/features/emote-effects). |
| **Clips** | `/clips.html` | `1920×1080` | Plays back downloaded Twitch clips with clipper and game info. |
| **Stream Chat** | `/chat.html` | `400×600` | Renders live Twitch chat with badges and Twitch/7TV/BTTV/FFZ emotes in vertical or horizontal ticker mode. |
| **Stream Timer** | `/timer.html` | `420×160` | Synchronized countdown/countup timer controlled from the dashboard or timer sub-actions. |
| **Poll** | `/poll.html` | `480×460` | The running Twitch poll with live bars, then its result. Hidden when there isn't one. |
| **Prediction** | `/prediction.html` | `520×740` | The running Twitch prediction with live bars, then its result. Hidden when there isn't one. |
| **Counters** | `/counter.html` | `400×160` | Live on-screen display for death counters and custom named counters. |
| **Fishing** | `/fishing.html` | `500×300` (or `1920×1080`) | Real-time fishing catch notifications, fish artwork, rarity badges, and XP progress. |
| **Fishing Tournaments** | `/fishing-tournaments.html` | `620×380` | Live tournament leaderboard and countdown timer during active fishing tournaments. |
| **Fishing Goal** | `/fishing-goal.html` | `480×110` | The channel fishing goal and its progress. Hidden while the goal is off. |
| **Game Night** | `/game-night.html` | `420×360` | Standings of the running game night. Hidden when there isn't one. |
| **Wheel Spin** | `/wheel.html` | `1920×1080` | Interactive spinning prize wheel and viewer name wheel. |
| **UFO Claw Machine** | `/ufo.html` | `1920×1080` | Arcade mechanical claw machine for prize set draws and viewer draws (`!joinclaw`). |
| **Parachute Drop** | `/parachute.html` | `1920×1080` | Parachute Drop minigame (`!drop`, `!droplets`). |
| **Plinko Bounce** | `/plinko.html` | `1920×1080` | Plinko Bounce pegboard minigame (`!plinko`). |
| **Balloon Ascent** | `/balloon.html` | `1920×1080` | Balloon Ascent sky-arch minigame (`!balloon`, `!balloonhazards`). |
| **Golf (Chip & Putt)** | `/golf.html` | `1920×1080` | Edge-strip Golf Chip & Putt minigame (`!golf`, `!ball`). |
| **Racing & Destruction Derby** | `/racing.html` | `1920×1080` | Perimeter/edge/arena Racing & Destruction Derby minigame (`!race`, `!timetrial`). |
| **Platforms Roulette** | `/platform.html` | `1920×1080` | Edge-strip pads that fall one by one; the last pad standing wins (`!platform`). |
| **Starship Status** | `/starship-status.html` | `520×180` | Compact Starship Expedition status panel showing ship, sector, hull/supplies, crew, and next-event countdown. |
| **Starship Event** | `/starship-event.html` | `620×360` | Starship Expedition boarding, branching crew vote options (`!sv`), live vote bars, and outcome stories. |
| **Stream Credits** | `/credits.html` | `1920×1080` | End-of-stream credits. |

## Options

- **Choose a layout:** `/overlay.html?layout=Gameplay&key=…`. Without `layout`, the default one is shown.
- **OBS on another computer:** use the bot computer's name or address instead of `localhost`.

## Settings in OBS

| Setting | Use |
|---|---|
| Width and height | The size above, or your layout's size |
| Control audio via OBS | On, to see alert sounds in the mixer |
| Shutdown source when not visible | Off for alerts and games, so they're ready when something happens |
