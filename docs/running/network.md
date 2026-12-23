# Open it from other devices

## On your home network

Other devices can open the dashboard at the bot computer's name or address, such as `http://my-pc:5000`. If it doesn't load, allow port 5000 through that computer's firewall.

**Signing in is the catch.** Twitch only accepts `http://` for `localhost`. Anywhere else needs `https://`. Overlays and the Stream Deck don't sign in, so they're fine without it.

### Turn on HTTPS

1. In the bot's folder, open `appsettings.json` and add an `Https` entry:

   ```json
   "Kestrel": {
     "Endpoints": {
       "Http": { "Url": "http://0.0.0.0:5000" },
       "Https": { "Url": "https://0.0.0.0:5001" }
     }
   }
   ```

2. In the [Twitch developer console](https://dev.twitch.tv/console/apps), add a second redirect URL to your app: `https://my-pc:5001/redirect`, with your computer's name.
3. Restart the bot and open `https://my-pc:5001`.

The bot makes its own certificate, so your browser warns you the first time. That's expected on your own network. Use the computer's name rather than its number if you can: some YouTube songs refuse to play otherwise.

## A remote server

For yourself, an SSH tunnel is simplest. It needs no domain, certificate or open port:

```bash
ssh -L 5000:localhost:5000 your-server
```

While it's connected, `http://localhost:5000` on your computer is the bot on the server.

## For your viewers

Your viewers can use the bot's website too, for commands, leaderboards, giveaways and the fishing shop. For that, it needs a public `https://` address with a real certificate:

- **A Cloudflare Tunnel** needs no open ports on your router. Point it at `http://localhost:5000`. [The extension guide](/twitch-extension-setup) has the steps.
- **A reverse proxy** such as Caddy, nginx or Traefik on a server with a domain also works.

Then add `https://your-domain/redirect` to your Twitch app's redirect URLs.

### Upload limits

**Max Upload Size** at the top of **Configuration → Tools → Media Library** sets the largest file you can upload anywhere in the bot: media, alerts, sounds, fish and Starship event imports. It starts at 50 MB and goes up to 100 MB. Backups have their own, larger limit.

A proxy can refuse a file before the bot sees it. nginx allows only 1 MB unless you change it, so set it at least as high as **Max Upload Size**, or higher for backups:

```nginx
client_max_body_size 100m;
```

Put it in the `server` block for the bot, then reload nginx. A refused upload shows **HTTP 413**.

::: danger Don't forward port 5000 on your router
Plain `http://` sends sign-ins and tokens unprotected. Always put HTTPS in front.
:::
