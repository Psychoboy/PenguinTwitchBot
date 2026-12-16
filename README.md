# PenguinTwitchBot

**A free Twitch bot that runs on your own computer: commands, alerts, overlays, points, song requests and stream games in one app.**

[Documentation](https://psychoboy.github.io/PenguinTwitchBot/) · [Your first 15 minutes](https://psychoboy.github.io/PenguinTwitchBot/start/first-steps) · [Questions and ideas](https://github.com/Psychoboy/PenguinTwitchBot/discussions) · [Report a bug](https://github.com/Psychoboy/PenguinTwitchBot/issues/new/choose)

![The dashboard](docs/public/screenshots/games.png)

## Install

| System | Install | Guide |
|---|---|---|
| **Windows** | **[Download the installer](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-Windows-x64-Setup.exe)** ([ARM](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-Windows-arm64-Setup.exe)) | [Windows](https://psychoboy.github.io/PenguinTwitchBot/start/windows) |
| **Linux** | `curl -fsSL https://raw.githubusercontent.com/Psychoboy/PenguinTwitchBot/main/packaging/linux/install.sh \| bash` | [Linux](https://psychoboy.github.io/PenguinTwitchBot/start/linux) |
| **macOS** | [Apple silicon](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-macOS-arm64.zip) or [Intel](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-macOS-x64.zip) | [macOS](https://psychoboy.github.io/PenguinTwitchBot/start/macos) |
| **Docker** | Save [compose.yaml](compose.yaml), then `docker compose up -d` | [Docker](https://psychoboy.github.io/PenguinTwitchBot/start/docker) |

Your browser opens a setup page that takes about five minutes. If it doesn't, go to `http://localhost:5000`.

Windows may say it "protected your PC", because the installer isn't signed. Click **More info**, then **Run anyway**. [Why, and how to check your download](https://psychoboy.github.io/PenguinTwitchBot/start/windows#why-windows-shows-a-warning).

> **Early testing:** the bot is in daily use, but expect some bugs. Please [report them](https://github.com/Psychoboy/PenguinTwitchBot/issues/new/choose).

## What it does

- **Commands and automation.** Connect commands, follows, subs, raids, cheers, timers and channel points to chat messages, sounds, alerts, OBS and more. Start from a recipe or a starter pack, with no code.
- **Alerts and overlays.** Arrange alerts, chat, timers, counters and games in a visual editor, and add one browser source to OBS.
- **Stream games.** Parachute drops, plinko, balloons, curling, golf, racing, a space expedition, a claw machine, a prize wheel and fishing, all played from chat.
- **Chat games.** Gamble, slots, heists, duels, roulette, raffles and giveaways.
- **Points.** As many kinds as you like, earned by watching, subbing, cheering or joining raids.
- **Song requests.** A YouTube player with playlists, voting, bans and cooldowns.
- **Text-to-speech.** Voices that run on your computer, with no account.
- **Community tools.** Automatic shoutouts with clips, quotes, counters, viewer profiles and word filters.
- **A website for your viewers.** Commands, leaderboards, giveaways and the fishing shop.
- **Optional extras.** Discord, weather, OpenAI, Stream Deck, and a [Twitch panel extension](docs/twitch-extension-setup.md).

Your viewers, points and settings stay on your machine, with automatic backups.

## Coming from another bot?

See [how it compares](https://psychoboy.github.io/PenguinTwitchBot/switching/compare), including what it doesn't do, and the guides for [Streamlabs Chatbot](https://psychoboy.github.io/PenguinTwitchBot/switching/streamlabs-chatbot), [StreamElements](https://psychoboy.github.io/PenguinTwitchBot/switching/streamelements) and [Streamer.bot](https://psychoboy.github.io/PenguinTwitchBot/switching/streamerbot).

## Help

- [Troubleshooting](https://psychoboy.github.io/PenguinTwitchBot/help/troubleshooting) and [common questions](https://psychoboy.github.io/PenguinTwitchBot/help/faq)
- Every dashboard page has a **?** button that explains it
- Ask in [Discussions](https://github.com/Psychoboy/PenguinTwitchBot/discussions)

## Contributing

Bug reports, ideas and pull requests are welcome. [CONTRIBUTING.md](CONTRIBUTING.md) explains how to build the bot from source.

[![.NET Linux](https://github.com/Psychoboy/PenguinTwitchBot/actions/workflows/dotnet.yml/badge.svg)](https://github.com/Psychoboy/PenguinTwitchBot/actions/workflows/dotnet.yml)
[![.NET Windows](https://github.com/Psychoboy/PenguinTwitchBot/actions/workflows/dotnet-win.yml/badge.svg)](https://github.com/Psychoboy/PenguinTwitchBot/actions/workflows/dotnet-win.yml)
[![CodeFactor](https://www.codefactor.io/repository/github/psychoboy/penguintwitchbot/badge)](https://www.codefactor.io/repository/github/psychoboy/penguintwitchbot)
[![Codacy Badge](https://app.codacy.com/project/badge/Grade/3e4574fdb5b9423fb850c40b5d4a14aa)](https://app.codacy.com/gh/Psychoboy/PenguinTwitchBot/dashboard?utm_source=gh&utm_medium=referral&utm_content=&utm_campaign=Badge_grade)

## License

[MIT](LICENSE). Not affiliated with Twitch.

Limited AI assistance was used for parts of the code and documentation.
