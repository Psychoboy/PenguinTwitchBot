# Install on Windows

1. Download the **[Windows installer](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-Windows-x64-Setup.exe)** and run it. (Windows on ARM: use [this installer](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-Windows-arm64-Setup.exe).)
2. If Windows says **"Windows protected your PC"**, click **More info**, then **Run anyway**. See [why this appears](#why-windows-shows-a-warning).
3. Follow the installer. It doesn't need administrator rights.
4. Leave the option to start the bot ticked and finish.

A window with text opens: that's the bot itself. Keep it open while you stream, and close it to stop the bot. Your browser opens the setup page a few seconds later. If it doesn't, go to `http://localhost:5000`.

**Next:** [Set up the bot](/start/setup)

## Starting it later

The Start Menu has a **Penguin Twitch Bot** folder:

- **Penguin Twitch Bot** starts the bot.
- **Open Dashboard** opens the dashboard in your browser.
- **Run Setup Again** lets you change accounts or the database.

To start it with Windows, tick that option in the installer. You can run the installer again to change it.

## Why Windows shows a warning

Windows warns about programs that aren't signed with a paid certificate, and this one isn't. If you'd like to check your download, compare its SHA-256 with the one GitHub shows next to the file on the [release page](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest). In PowerShell:

```powershell
Get-FileHash .\PenguinTwitchBot-Windows-x64-Setup.exe
```

## Without the installer

Download the portable zip ([x64](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-Windows-x64-Portable.zip), [ARM](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-Windows-arm64-Portable.zip)), unzip it into a folder of its own, and run `PenguinTwitchBot.exe`. Don't use `Program Files` or a folder synced by OneDrive: the bot keeps its settings and database next to the program.

## Uninstalling

Use **Settings → Apps** in Windows. The uninstaller asks whether to delete your settings and data, and keeps them unless you say yes.
