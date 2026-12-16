# From Streamer.bot

You'll feel at home: both bots use actions, triggers, sub-actions, queues and `%variables%`.

## What you gain and lose

**You gain** things that are ready to use: viewer points, overlay games, an overlay editor, song requests, giveaways, fishing, and a website for your viewers. It also runs on Linux, macOS and Docker.

**You lose** YouTube and Kick, C# code in actions, MIDI and voice control, and most of the integrations with other apps.

Many people run both. This bot can handle chat, points and games while Streamer.bot handles the rest.

## Where things are

| Streamer.bot | PenguinTwitchBot |
|---|---|
| Actions, sub-actions, triggers | **Actions → Manage Actions** |
| Action queues | **Actions → Queues** |
| Commands | **Commands → Action Commands** |
| Timed actions | **Actions → Timers** |
| Global variables | **Actions → Global Variables** |
| Action history | **Actions → History** |
| If/else | **Logic: If/Else** step |
| OBS connections | **Configuration → OBS Connections** |
| Import and export | **Import** and **Export** on Manage Actions. The formats differ, so actions can't be copied between the bots |
| Speaker.bot | Text-to-speech is [built in](/reference/features/voices/engines) |
| C# code | Not supported. Use the steps provided, or call a web address |

## Variables

| Streamer.bot | PenguinTwitchBot |
|---|---|
| `%user%` | `%user%` |
| `%rawInput%` | `%rawInput%` or `%args%` |
| `%input0%` | `%target%` |
| `%targetUser%` | `%targetUser%` |

The **Available Variables** button in the action editor lists what each trigger gives you.

## Use them together

**Streamer.bot can run this bot's actions.** Add a step that fetches a web address, or a small `curl` command, as described in [Stream Deck and scripts](/guides/stream-deck).

**List Streamer.bot's commands for your viewers.** Add them under **Commands → External Commands** and they appear on this bot's commands page.

Make sure only one bot answers each command.

*Checked on 15 December 2026 against the [Streamer.bot documentation](https://docs.streamer.bot).*
