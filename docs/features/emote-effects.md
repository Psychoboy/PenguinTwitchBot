# Emote effects

Puts chat emotes on your stream. Emotes from chat float up, commands and actions make them rain, explode or spell words, a counter shows combos, and in season they wear hats.

Emotes in other chat commands count too, such as `!hug Kappa`. Only the Emote Effects commands themselves, and aliases to them, don't also float.

Open **Stream Tools → Emote Effects**.

## Set it up

1. Turn on **Emote Effects** under **Configuration → App Settings → Features**.
2. Add the **Emote Effects** widget in the [Overlay Editor](/features/overlay-editor), covering the whole canvas.
3. On the **Effects** tab, open an effect and click **Test**.

## Effects

| Effect | What it does | Command |
|---|---|---|
| Float Up | Rises from the bottom. Used for emotes from chat | `!emotefloatup` |
| Float Down | Drifts down from the top | `!emotefloatdown` |
| Rain | Falls from the top | `!emoterain` |
| Fountain | Shoots up from the bottom and falls back | `!emotefountain` |
| Explode | Bursts out from one point | `!emoteexplode` |
| Firework | A rocket rises and bursts into emotes | `!emotefirework` |
| Bounce | Bounces off the edges | `!emotebounce` |
| Bouncy Balls | Thrown or dropped in, bounces along the floor and rolls off screen | `!emoteballs` |
| Pile Up | Falls and stacks at the bottom, then fades | `!emotepile` |
| Vortex | Spirals into the center | `!emotevortex` |
| Orbit | Circles the center | `!emoteorbit` |
| Wave | Crosses the screen in a wave | `!emotewave` |
| Spell Text | Draws a word out of emotes | `!emotetext HYPE` |
| Giant Stamp | One huge emote slams in and shakes the screen | `!emotestamp` |
| Stampede | A herd runs across the bottom | `!emotestampede` |
| Emote Cube | A spinning cube made of emotes bursts apart | `!emotecube` |
| Emote Splosion | A big burst in a random style, with lots of emotes | `!emotesplosion` |

Each effect has its own count, duration, size, size variance and speed. Spin, Wobble, Pulse, Fade out, Glow and Rainbow can be mixed. Rainbow uses the most GPU, so it starts off.

- **Tilt** turns each emote to a random fixed angle, up to that many degrees either way. It stacks with Spin.
- **Randomness** (0 to 100%) widens the spread, paths and timing, so no two plays look the same. Spell Text starts low so the word stays readable.
- **Seasonal decorations** turns hats on or off for that effect. Spell Text starts with it off.

**Spell Text** draws each letter like a scoreboard: a 5 by 7 grid of dots with one emote per dot, so it stays readable. A letter takes 10 to 20 emotes, and long text wraps onto up to three lines. It always uses as many emotes as its letters need, so Count, Size and the emote limits don't apply; the text length does. From chat, text longer than **Max Spell Text length** (25 at first) is cut to fit, and the bot writes a line to the logs. Actions can use up to 30 characters, such as `%DisplayName% RAID`. It writes letters, numbers, spaces, `!` and `?`.

**Emote Splosion** is the big one, for something like a `!spam` alias. Each time it plays one of the styles you tick (Explode, Firework, Fountain and Emote Cube to start) using that style's settings, but with the Splosion's count, 150 to start. One emote makes a screen full of it; several are mixed by how often each was typed, so `!emotesplosion Kappa Kappa LUL` is two thirds Kappa. From its chat command it skips **Emotes per second** and **Max emotes per effect**, so keep that command for moderators or give it a cooldown or cost. Combos, chat emotes and actions still use those limits, unless the action has **Ignore Limits** on. **Max on screen** still applies, so raise it on the widget if you raise the count.

## Commands

Viewers put emotes after the command, such as `!emoterain Kappa PogChamp`. Repeating an emote makes more of it, so `!emoterain Kappa Kappa PogChamp` is two thirds Kappa. A number sets the count, such as `!emoterain Kappa 30`, up to **Max emotes per effect**. With no emotes, the command uses your **Fallback emotes**, or random channel emotes. Turn on **Chat commands need emotes** to make viewers include one: a command without one doesn't play and its cooldown doesn't start. Actions and combos still use the fallback.

**Reply with how to use a command** answers a command that's missing its emotes, or Spell Text's text, with its usage. Only people allowed to use the command get a reply. Turn it off for silence.

`!emoteclear` (moderators) removes everything from the overlay.

Each command starts for moderators only, with a 30 second global cooldown. Open them to viewers, add a cost or change aliases in **Commands → Default Commands**, or play effects from actions instead.

## Emotes in chat

**Show emotes used in chat** plays the chosen effect once for each emote a viewer sends, one copy each, whatever the effect's count. Spell Text writes the emote's name instead. Choose who it counts for, a cooldown per viewer, and how many emotes one message can show. **Show repeated emotes** (on by default) shows every copy, so `Kappa Kappa PogChamp` shows 3; turn it off to show each emote once per message. Either way, for combos, an emote counts once per message however often it's repeated. Known Bots are ignored. Pick which emote sources count: Twitch, BTTV, FFZ and 7TV. **Blocked emotes** are never shown, anywhere.

## Limits

These keep a busy chat from slowing OBS down:

| Limit | What it does |
|---|---|
| Emotes per second | Shared by chat, commands and actions. Short bursts up to twice this are allowed |
| Max emotes per effect | Caps what a command or action asks for |
| Max on screen | Set on each widget in the Overlay Editor. New emotes are skipped while it's full |

Nothing waits in line. If the overlay was closed or the bot couldn't reach it, emotes from then are dropped, so reopening the source never plays a backlog. The sub-action's **Ignore Limits** skips the first two limits, for your own events such as raids.

## Combos

A combo grows each time chat uses the same emote within **Window between uses** of the last use. Once it reaches **Combo starts at**, each of these can be turned on or off:

- **Show the combo counter**: an "x12 COMBO" badge in the corner you pick.
- **Play an effect at combo levels**: for example Explode at 10 and Firework at 25.
- **Fire the Emote Combo trigger**: runs actions when a combo starts and at each level.

Turn off **Track emote combos** to turn all of it off.

## Seasonal

Puts a decoration on each emote: a Santa hat, a party hat, a heart, a clover hat or a witch hat, or your own image. **Auto** picks one by date:

| Dates | Decoration |
|---|---|
| Dec 1 to 26 | Santa hat |
| Dec 27 to Jan 2 | New Year party hat |
| Feb 7 to 14 | Heart |
| Mar 10 to 17 | Clover hat |
| Oct 15 to 31 | Witch hat |

**Date overrides** set a decoration for your own dates in Auto, every year, such as a birthday hat on your stream's birthday or no hats on a charity stream. They come before the built-in dates, the first match wins, and a range can wrap past New Year, such as Dec 30 to Jan 3. Pick **Custom image** to use your own picture for just those dates.

You can also pick one to use all year, such as the birthday hat. Set what share of emotes get one, its size and position. **Falling snow, hearts, confetti or leaves** adds a light layer for the season.

## The widget

Each Emote Effects widget has its own **Scale**, **Max on screen** and counter position. It can also hide chat emotes, commands, sub-actions, combo effects or the counter, so another layout can show only some of them.

## Actions

- The [Emote Effect sub-action](/actions/sub-actions#emote-effect) plays any effect from any trigger, such as a sub or a raid.
- The [Emote Combo trigger](/actions/triggers#chat) gives `%Emote%`, `%EmoteUrl%` and `%ComboCount%`.
