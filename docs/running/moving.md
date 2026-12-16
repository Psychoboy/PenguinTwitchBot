# Move to another computer

1. **On the old computer,** open **Configuration → Tools → Backups**, click **Create Backup**, then **Download** it.
2. Copy `appsettings.secrets.json` from the bot's folder as well. If you use Google text-to-speech, copy `gtts.json` too.
3. **Stop the old bot.** Two bots on one channel both answer every command.
4. **Install the bot on the new computer:** [Windows](/start/windows), [Linux](/start/linux), [macOS](/start/macos) or [Docker](/start/docker).
5. Stop the new bot, put `appsettings.secrets.json` in its folder, and start it. It skips setup, because it has your sign-ins.
6. Open **Backups**, click **Upload Backup (.zip)**, then **Restore**.
7. Open **Overlay Editor**, copy the address again and update OBS if the bot's address changed.

You can skip step 2 and go through setup on the new computer instead. You'll sign in again, and get a new `webauth` token for your [Stream Deck](/guides/stream-deck).

## Where the bot's folder is

| Installed with | Folder |
|---|---|
| Windows installer | `%LOCALAPPDATA%\Programs\PenguinTwitchBot` |
| Linux script | `~/.local/share/penguintwitchbot` |
| Docker | `/data` in the container (the `penguintwitchbot` volume) |
| A zip | Wherever you unzipped it |

With Docker, copy the file in, give it to the bot's user, and restart:

```bash
docker compose cp appsettings.secrets.json penguintwitchbot:/data/
docker compose exec penguintwitchbot chown --reference=/data /data/appsettings.secrets.json
docker compose restart
```

Switching between Windows, Linux, macOS and Docker works the same way.
