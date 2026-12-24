# Emote Effects

Puts chat emotes on stream: emotes from chat float up, commands and actions play effects, combos build up, and in season emotes wear hats.

1. Turn on **Emote Effects** in **App Settings → Features**.
2. Add the **Emote Effects** widget in the **Overlay Editor**, covering the whole canvas.
3. On **Effects**, open an effect and click **Test**. Tests use your saved settings, so save first.

## Tabs

- **General & Limits**: who shows emotes from chat (emotes in other commands, such as `!hug Kappa`, count; the Emote Effects commands and their aliases don't float twice), which emote sources count, the limits, and the fallback and blocked emotes. **Chat commands need emotes** stops commands from using the fallback, and **Reply with how to use a command** can be turned off for silence.
- **Effects**: count, duration, size, speed, tilt, randomness, spin, wobble, pulse, glow, rainbow and seasonal hats for each effect. Emotes from chat show one copy each, repeats included unless **Show repeated emotes** is off (up to **Max emotes from one message**), whatever the count, except Spell Text, which writes the emote's name. Spell Text draws letters like a scoreboard, one emote per dot, and wraps long text. It uses as many emotes as its letters need, so Count, Size and the emote limits don't apply. From chat, text longer than **Max Spell Text length** (25 at first) is cut to fit, with a line in the logs; actions can use up to 30 characters. **Emote Splosion** plays one of the styles you tick, with that style's settings and the Splosion's count, mixing the typed emotes by how often each was typed. From its chat command it skips Emotes per second and Max emotes per effect, but not Max on screen. Combos, chat emotes and actions still use those limits unless the action has **Ignore Limits** on.
- **Combos**: when a combo starts, the counter, effects at combo levels, and the **Emote Combo** trigger. Turn off **Track emote combos** to turn it all off.
- **Seasonal**: a hat or decoration on each emote, picked by date or chosen by you, and an optional snow or confetti layer. In Auto, **Date overrides** set your own decoration for dates you choose, every year, ahead of the built-in seasons.
- **Commands**: the chat commands. They start for moderators only. Their cooldown, cost and rank are in **Default Commands**.

## Limits

**Emotes per second** is shared by chat, commands and actions. **Max emotes per effect** caps what a command asks for. Each widget has **Max on screen**. Nothing waits in line: emotes that can't show now are skipped, so reopening the OBS source never plays a backlog.

## Actions

The **Emote Effect** sub-action plays any effect from any trigger. Pick its emotes with the emote picker, or use `%Emote%` from the trigger. **Ignore Limits** is for your own events, not viewer redeems.
