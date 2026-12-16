# Stream Deck and scripts

Anything that can send a web request can run the bot's commands and actions: a Stream Deck, a macro pad or a script.

## Find your token

Open `appsettings.secrets.json` in the bot's folder and copy the value of `webauth`. Setup created it.

::: danger Treat it like a password
Anyone who has this token and can reach your bot can run any command as you. Don't show it on stream.
:::

## Run an action

```bash
curl -X POST "http://localhost:5000/actions/Discord%20link" -H "webauth: YOUR_TOKEN"
```

Use the action's name, with `%20` for spaces. Anything after `?` becomes a variable in the action. With `?target=friend`, the action can use `%target%`.

## Run a command

This does the same as typing the command in chat:

```bash
curl -X PUT "http://localhost:5000/commands" -H "webauth: YOUR_TOKEN" -H "user: yourchannel" -H "message: !death +"
```

| Header | Value |
|---|---|
| `webauth` | Your token |
| `user` | The name to run it as, usually your channel |
| `message` | The command, as you'd type it |

| Reply | Meaning |
|---|---|
| `200` or `202` | It worked |
| `403` | The token is wrong |
| `404` | There's no action with that name |
| `409` | The action is disabled |

## On a Stream Deck

**With a plugin:** search the [Elgato Marketplace](https://marketplace.elgato.com/stream-deck) for an HTTP request or webhook plugin. Set the method to `POST`, the address to `http://localhost:5000/actions/Your%20action`, and add a header named `webauth` with your token.

**Without a plugin,** on Windows:

1. Save this as `discord.bat`:

   ```bat
   @echo off
   curl -X POST "http://localhost:5000/actions/Discord%%20link" -H "webauth: YOUR_TOKEN"
   ```

   In a `.bat` file, `%` is written twice.
2. Add a **System → Open** button and choose that file.

On macOS, save the `curl` line in a `.sh` file starting with `#!/bin/bash`, run `chmod +x` on it, and open that instead.

## From another computer

Replace `localhost` with the bot computer's address, such as `http://192.168.1.20:5000`. Don't open this port to the internet without [HTTPS](/running/network).
