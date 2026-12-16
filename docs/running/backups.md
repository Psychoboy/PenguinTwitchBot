# Backup and restore

The bot makes a backup each time it starts and once a day, and deletes old ones. They're kept in `Data/backups` in the bot's folder.

## What's in a backup

**Included:** commands, actions, viewers, points, giveaways, dashboard settings, and the images, sounds and videos you uploaded.

**Not included:** your Twitch sign-ins and API keys. Those are in `appsettings.secrets.json`. Copy that file somewhere safe yourself, and never share it.

## Keep a copy elsewhere

A backup on the same disk doesn't help if the disk fails. Open **Configuration → Tools → Backups** and click **Download** now and then. Do it before big changes too.

## Restore

1. Open **Configuration → Tools → Backups**.
2. If the backup isn't in the list, click **Upload Backup (.zip)**. If it's larger than 2 GB, copy it into `Data/backups` instead.
3. Click **Restore** next to it and confirm.

::: danger This replaces your current data
Anything that happened after the backup was made is lost, including points earned since. The bot tries to back up the current state first, but download one yourself to be sure.
:::

Media Library files are added to the ones you have now. Sounds, alert images and fish images go back to how they were. A media file that can't be restored is skipped and noted in the log.

**More:** [Backups](/reference/features/backups/overview) · [How long backups are kept](/reference/features/backups/retention)
