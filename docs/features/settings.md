# Settings and upkeep

The pages under **Settings** and **Maintenance** that keep the bot running, and what each setting does.

## Bot Authentication

Shows whether the bot is connected to your two Twitch accounts.

- **The streamer account** lets the bot see follows, subs, raids and channel points, and change your title and game.
- **The bot account** is the name that chats. It can be the same account.

| Button | When to use it |
|---|---|
| Sign In as Streamer, Sign In as Bot | An account is disconnected, or a new feature needs more permission |
| Refresh Token | It says disconnected, but you signed in before |
| Test Ping | To check that the bot can chat |

The bot renews its sign-ins by itself. If you enter another Client ID, sign in to both accounts again.

**Streaming from a new address?** Add it to your Twitch app's redirect URLs first, with `/redirect` at the end. Anything but `localhost` needs `https`. See [Open it from other devices](/running/network).

**Twitch Extension Shared Secret** is only for the [panel extension](/twitch-extension-setup).

## Bot Settings

### General

| Setting | What it does |
|---|---|
| Application Title | The name in the browser tab and the menu |
| Default Location | Used when someone types only `!weather` |
| Star Citizen Referral URL | The support link in the menu. The original one supports the bot's developer |

### Data Retention

| Setting | Default |
|---|---|
| Chat History Months To Keep | 12 |
| IP Log Months To Keep | 6 |
| TTS Audio Max Age (Hours) | 1 |
| Clips Cache Max Age (Days) | 30 |
| Usage Analytics Days To Keep | 365 |

::: danger 0 deletes everything
For chat history and IP logs, `0` doesn't mean "keep forever". It deletes everything at the next clean-up.
:::

### Feature Services

Turn off what you don't use, such as Fishing or the Discord bot. Its commands stop, and the dashboard warns you about actions that need it. You don't need to restart the bot.

**Restart** next to a feature is worth a try when only that feature is stuck.

### Scheduled Jobs

Jobs the bot runs by itself:

| Job | When |
|---|---|
| Trigger Backup | Every day at 12:00 |
| Clean-ups for clips, chat logs, IP logs, cooldowns and TTS audio | Between every 30 minutes and once a day |
| Update Discord Events | Every 5 minutes |
| Post Schedule | Mondays at 9:00 |
| Update Posted Schedule | Every day at 10:00 |
| Validation Sanity Check | Every day at 5:00 |
| Refresh Emote Cache | Every day at 3:00 |
| Update Roles: gets editors, moderators, VIPs and subscribers from Twitch, and takes bot access away from people who are no longer editors or moderators. Always on | Every hour |
| Sync Subscribers | Every day at 4:00, if the bot was disconnected since the last time |

Times are in your computer's time zone. To change one, use the **Cron Builder**, apply it to the job, save and restart the bot.

**Refresh Emote Cache Now** picks up new channel emotes without waiting.

## Announcements

Shows a banner at the top of the bot's website for everyone who visits, signed in or not, such as "No stream this week". It isn't posted in chat. For that, use a [timer](/actions/timers).

1. Open **Settings → Announcements** and click **Add Announcement**.
2. Write the message. Markdown works, for links and bold text.
3. Choose a color with **Severity**.
4. Set a start and end date if you like, in the bot computer's time. Without them it shows until you delete it.

The list shows which ones are active, scheduled or expired. Visitors can close a banner.

## Media Library

**Overlays & OBS → Media Library** holds the images, GIFs, videos and sounds you use in alerts, games, giveaways and overlays. Most pages that need a file let you pick one from here or upload it on the spot.

| Kind | Files that work |
|---|---|
| Images | GIF, PNG, JPG, WebP |
| Videos | WebM, MP4, OGG |
| Sounds | MP3, WAV, OGG, AAC, Opus, WebM, M4A |

- The copy button copies a file's address, for places that ask for a URL.
- **Max Upload Size** is the limit for every upload in the bot. See [Open it from other devices](/running/network) if you use a reverse proxy.

::: warning Check before you delete
The bot doesn't check whether an alert or game still uses a file.
:::

## Themes

Changes the colors of the dashboard and the bot's website. For the look of games, see [Game themes](/reference/features/drop-games/themes).

- There are five: **Default, Penguin Arctic, Midnight Purple, Cyberpunk** and **Forest Emerald**.
- The star sets what visitors see first. Everyone can choose another enabled theme for themselves.
- **New Theme** or **Duplicate** makes your own. **Preview Across App** shows it on every page before you save.
- **Export** and **Import** share a theme as a file.

::: warning
**Reset to Presets** deletes the themes you made. Export them first.
:::

## Usage Analytics

**Maintenance → Usage Analytics** shows what viewers really use: commands, rewards, games, actions, emotes, fishing and website pages. The list of what nobody touched is handy before tidying up.

- Each tab is one area. Choose 7, 30 or 90 days, or a year, at the top right.
- Select someone under **Most Active Viewers** to see what they used. Website pages are only counted as totals.
- In its **Settings** tab, turn off areas you don't want counted, and set **Days To Keep**. Turning an area off keeps what was already counted.

The numbers stay on your computer.

## Validation Status

**Maintenance → Validation Status** looks for things that can't work: a step that runs a deleted action, two commands with one name, an OBS step without a connection, a feature that's turned off, or a fish picture that's missing or out of date. It never changes anything.

- **Error:** won't work.
- **Warning:** probably not what you want.
- **Note:** only good to know, such as a command that nothing uses.

Click **Fix** to open the right page, then **Run Again**. If something is meant to be that way, **Ignore** it. Find it again with **Show ignored**.

It also runs every day and writes what it finds to the log. [Everything it checks](/reference/features/validation/rules).

## Updates & Logs

[Updating](/running/updating) covers updates and going back.

**Download Latest Log** gives you the file to send when you [report a bug](/help/report-a-bug). Read through it first, because it can contain viewer names and chat.

**Updater Log** shows what happened during the last updates, if one went wrong.

## Backups

[Backup and restore](/running/backups) covers making, downloading and restoring them.

**Backup Retention** sets how many to keep. A backup is deleted when it passes either limit.

| Setting | Default |
|---|---|
| Max Backups to Keep | 15 |
| Max Days to Keep | 15 |
| Chat History Months to Include | 12. Fewer makes backups much smaller |

## Websocket Queues

How the bot talks to your overlays. You normally don't need to change anything here, but it's useful when something doesn't show up.

**Is OBS connected?** Look for your overlay under **Current Status**. If it isn't there, the browser source isn't loaded or has the wrong address.

| Column | What it means |
|---|---|
| Topics | What it listens to. An alert needs `alerts` or `all` |
| Dropped | Messages it was too slow to receive |
| Peak pending | The most that ever waited |

**If Dropped keeps rising,** that source can't keep up. Lower the quality of heavy widgets such as fireworks first. If that doesn't help, raise **Per-websocket queue capacity** from 250 to 500. Changing it reconnects all overlays.

**Clear global queue** throws away everything that's waiting. `!pausealerts` and `!resumealerts` pause and resume alerts from chat.
