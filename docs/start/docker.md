# Install with Docker

1. Save [compose.yaml](https://raw.githubusercontent.com/Psychoboy/PenguinTwitchBot/main/compose.yaml) into an empty folder and set `TZ` in it to your time zone.
2. In that folder, run:

   ```bash
   docker compose up -d
   ```

3. Open `http://localhost:5000`. It asks for a setup code, which is in the log:

   ```bash
   docker compose logs
   ```

**Next:** [Set up the bot](/start/setup)

::: tip Docker on another machine?
Twitch only accepts sign-ins from `localhost` or an `https://` address. From your own computer, run `ssh -L 5000:localhost:5000 your-server`, leave it open, and go to `http://localhost:5000`.
:::

## Where your data is

Settings, database, backups, logs and uploaded media are all in the volume named `penguintwitchbot`, so replacing the container loses nothing. To use a folder instead, change the volume line to `./data:/data`, and set `PUID` and `PGID` to the user who should own the files.

## Updating

```bash
docker compose pull && docker compose up -d
```

The dashboard tells you when there's a new version, but can't install it for you in Docker. Use the `preview` tag instead of `latest` to try upcoming versions.

## Reaching OBS

`localhost` inside a container is the container itself. When you add an [OBS connection](/reference/features/obs/connections), use the streaming computer's address, such as `ws://192.168.1.20:4455`, or `ws://host.docker.internal:4455` with Docker Desktop on the same computer.
