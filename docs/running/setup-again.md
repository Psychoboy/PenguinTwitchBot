# Run setup again

You rarely need this, because most settings are in the dashboard. Use it to change the bot's account, your Twitch app or the database, or if you can't sign in.

| Installed with | How |
|---|---|
| Windows installer | Close the bot, then choose **Run Setup Again** in the Start Menu |
| Linux script | `~/.local/bin/penguintwitchbot setup` |
| Docker | Set `PTB_SETUP: "true"` under `environment` in `compose.yaml`, run `docker compose up -d`, and remove it afterwards |
| Anything else | Close the bot, then run `PenguinTwitchBot --setup` |

Then open `http://localhost:5000`.

## What happens to your settings

Nothing changes until you save on the last step, and only what you change. **Cancel and start the bot** leaves everything alone. The previous settings are kept as `appsettings.secrets.json.bak.1`.

If you change the **Client ID**, both accounts have to sign in again, because Twitch ties permission to the app.

Changing the **database** doesn't copy your data. See [Databases](/running/databases#switching-later).
