# Install on Linux

Run this as your normal user, without `sudo`:

```bash
curl -fsSL https://raw.githubusercontent.com/Psychoboy/PenguinTwitchBot/main/packaging/linux/install.sh | bash
```

It downloads the latest release, checks it, and runs the bot in the background as a service for your user. You can [read the script](https://github.com/Psychoboy/PenguinTwitchBot/blob/main/packaging/linux/install.sh) first.

Then open `http://localhost:5000` on that computer.

**Next:** [Set up the bot](/start/setup)

::: tip Installing on a server?
Twitch only accepts sign-ins from `localhost` or an `https://` address. From your own computer, run `ssh -L 5000:localhost:5000 your-server`, leave it open, and go to `http://localhost:5000`.
:::

## What it needs

A 64-bit x86 or ARM system such as Ubuntu, Debian or Fedora. If something is missing, the script tells you what to install. Alpine isn't supported; use [Docker](/start/docker) there.

## Controlling the bot

```bash
~/.local/bin/penguintwitchbot status    # is it running?
~/.local/bin/penguintwitchbot restart   # also: start, stop
~/.local/bin/penguintwitchbot logs      # follow what it's doing
~/.local/bin/penguintwitchbot setup     # run setup again
```

Everything is stored in `~/.local/share/penguintwitchbot`.

## Keep it running after you log out

The script tries to turn this on. If it says it couldn't, run:

```bash
sudo loginctl enable-linger $USER
```

## Uninstalling

This removes the bot and keeps your settings and data:

```bash
curl -fsSL https://raw.githubusercontent.com/Psychoboy/PenguinTwitchBot/main/packaging/linux/install.sh | bash -s -- --uninstall
```

Add `--delete-data` to remove those too. That can't be undone.
