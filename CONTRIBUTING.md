# Contributing

Contributions are welcome. The project is cross-platform and builds on Windows, Linux, and macOS.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- [Node.js 26+](https://nodejs.org/) (for building the React/Vite SPA in `PenguinTwitchBot.Web/`)
- Git

## Clone and Build

```bash
git clone https://github.com/Psychoboy/PenguinTwitchBot.git
cd PenguinTwitchBot

# Build the SPA frontend into PenguinTwitchBot/wwwroot/app
npm --prefix PenguinTwitchBot.Web ci
npm --prefix PenguinTwitchBot.Web run build

# Restore and build
dotnet build PenguinTwitchBot/PenguinTwitchBot.csproj

# Run the bot (the first run opens setup)
dotnet run --project PenguinTwitchBot/PenguinTwitchBot.csproj
```

## Publish (Self-Contained)

Run the frontend build step above (or use `./publish.sh`, which builds `PenguinTwitchBot.Web` automatically before publishing) so `PenguinTwitchBot/wwwroot/app/index.html` is included in the published output:

```bash
# Windows x64
dotnet publish PenguinTwitchBot/PenguinTwitchBot.csproj -c Release -r win-x64 --self-contained true

# Linux x64
dotnet publish PenguinTwitchBot/PenguinTwitchBot.csproj -c Release -r linux-x64 --self-contained true

# macOS arm64 (Apple Silicon)
dotnet publish PenguinTwitchBot/PenguinTwitchBot.csproj -c Release -r osx-arm64 --self-contained true
```

## Project Structure

| Project | Description |
|---------|-------------|
| `PenguinTwitchBot/` | Main bot service, REST v1 APIs that serve the React dashboard, and HTML5/Canvas stream overlays |
| `PenguinTwitchBot.Web/` | React + TypeScript + Mantine SPA frontend (compiled into `PenguinTwitchBot/wwwroot/app/`) |
| `PenguinTwitchBot.Database/` | EF Core database context, entities, repositories, and action/sub-action/trigger models |
| `PenguinTwitchBot.Migrations.Sqlite/` | EF Core migrations for SQLite |
| `PenguinTwitchBot.Migrations.Postgres/` | EF Core migrations for PostgreSQL |
| `PenguinTwitchBot.TwitchApi/` | Twitch Helix API, EventSub WebSocket, and IRC client library |
| `PenguinTwitchBot.Updater/` & `PenguinTwitchBot.Updater.Bootstrap/` | Self-updater and bootstrap utilities |
| `PenguinTwitchBot.Test/` & `PenguinTwitchBot.TwitchApi.Test/` | Unit and integration test suites |

## Running Tests

```bash
dotnet test PenguinTwitchBot.Test/PenguinTwitchBot.Test.csproj
npm --prefix PenguinTwitchBot.Web run test
```

## Docker

```bash
docker build -t penguintwitchbot .
docker run -p 5000:5000 -v penguintwitchbot:/data penguintwitchbot
```

## Documentation

The site in `docs/` uses [VitePress](https://vitepress.dev):

```bash
npm --prefix docs ci
npm --prefix docs run dev
```

Pages about the dashboard come from `PenguinTwitchBot/wwwroot/help/`, which the bot shows too, so edit them there. To add one, list it in `topics.json` in the same folder. Links between pages are checked when the site is built.

The site is published with each stable release. To publish sooner, run the **Docs** workflow by hand.

## Guidelines

- Please open an issue before starting work on a large feature so we can discuss the approach.
- Keep pull requests focused on a single concern.
- Ensure the project builds with no errors before submitting.
