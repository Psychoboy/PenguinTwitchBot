# Updating

The dashboard shows a notice when a new version is out. The bot backs up its data each time it starts, and updating never replaces your settings, data or uploaded media.

## From the dashboard

On Windows, Linux and macOS, open **Configuration → Tools → Updates & Logs** and click **Update Now**. The bot downloads the update, checks it, restarts and comes back by itself. Don't close it meanwhile.

::: warning Linux and macOS, coming from v0.4.4 or a v0.5.0 preview
Those versions had a fault that stops the bot starting after it updates itself. [Install the new version by hand](#linux-and-macos-from-v0-4-4-or-a-preview) once instead. Later updates work from the dashboard.
:::

## Other ways

Use the one that matches how you installed the bot. The installer and the install command each use a folder of their own, so on a copy you unzipped yourself they'd give you a second, empty bot.

- **Windows installer:** close the bot, then download and run the [latest installer](/start/windows).
- **Linux install command:** run the [install command](/start/linux) again.
- **Docker:** `docker compose pull && docker compose up -d`
- **A folder you unzipped yourself:** update from the dashboard, or unpack the new version over it as shown below.

## Linux and macOS, from v0.4.4 or a preview

1. [Download a backup](/running/backups), then stop the bot.
2. Download the file for your system from the [latest release](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest).
3. Unpack it over the bot's folder. These commands leave your settings, sounds and alert images alone.

   **Linux** (use `arm64` instead of `x64` on ARM):

   ```bash
   tar -xzf PenguinTwitchBot-Linux-x64.tar.gz \
     --exclude='./appsettings.json' \
     --exclude='./wwwroot/audio' \
     --exclude='./wwwroot/gifs' \
     -C /path/to/your/bot
   ```

   **macOS** (use `x64` instead of `arm64` on Intel):

   ```bash
   unzip -o PenguinTwitchBot-macOS-arm64.zip \
     -x appsettings.json 'wwwroot/audio/*' 'wwwroot/gifs/*' \
     -d /path/to/your/bot
   xattr -dr com.apple.quarantine /path/to/your/bot
   ```

4. Start the bot the way you usually do.

To switch to the Linux install command or Docker instead, see [Move to another computer](/running/moving). The steps are the same on one computer.

## Trying versions early

Turn on **Include pre-releases** on the same page. Previews get less testing, so download a [backup](/running/backups) first.

## Going back

If an update doesn't work for you, click **Restore Last Recovery** on the same page to return to the version you had. If the bot won't start at all, install the older version from the [releases page](https://github.com/Psychoboy/PenguinTwitchBot/releases) over it.

Older versions may not understand a database that a newer one has changed. If so, restore a backup from before the update.
