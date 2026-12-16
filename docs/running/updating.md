# Updating

The dashboard shows a notice when a new version is out. The bot backs up its data each time it starts, and updating never replaces your settings, data or uploaded media.

## From the dashboard

On Windows, Linux and macOS, open **Configuration → Tools → Updates & Logs** and click **Update Now**. The bot downloads the update, checks it, restarts and comes back by itself. Don't close it meanwhile.

::: warning Linux and macOS, coming from v0.4.4 or a v0.5.0 preview
Those versions had a fault that stops the bot starting after it updates itself. Install the new version by hand once instead. On Linux, run the [install command](/start/linux). On macOS, unzip the new version over the old folder. Later updates work from the dashboard.
:::

## Other ways

- **Windows:** close the bot, then download and run the [latest installer](/start/windows).
- **Linux:** run the [install command](/start/linux) again.
- **Docker:** `docker compose pull && docker compose up -d`

## Trying versions early

Turn on **Include pre-releases** on the same page. Previews get less testing, so download a [backup](/running/backups) first.

## Going back

If an update doesn't work for you, click **Restore Last Recovery** on the same page to return to the version you had. If the bot won't start at all, install the older version from the [releases page](https://github.com/Psychoboy/PenguinTwitchBot/releases) over it.

Older versions may not understand a database that a newer one has changed. If so, restore a backup from before the update.
