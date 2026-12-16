# Databases

The bot stores everything in **SQLite** by default: one file, nothing to install. That's right for almost everyone.

Choose **PostgreSQL** only if you already run it and want the bot's data there.

| | SQLite | PostgreSQL |
|---|---|---|
| Setup | None | You run the server |
| Where it is | `Data/PenguinTwitchBot.sqlite` | Your server |
| Connection | Automatic | `Host=localhost;Database=twitchbot;Username=postgres;Password=secret` |

Either way, the bot creates and updates its own tables when it starts.

## Switching later

Changing the database doesn't copy your data, so take it with you in a backup:

1. Open **Configuration → Tools → Backups**, then **Create Backup** and **Download** it.
2. [Run setup again](/running/setup-again) and choose the other database under **Advanced** on the last step.
3. When the bot is back, open **Backups**, upload the file and click **Restore**.

Keep the old database until you've checked that everything is there.
