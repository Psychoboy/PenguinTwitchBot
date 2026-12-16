# Install on macOS

1. Download the zip for your Mac: [Apple silicon](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-macOS-arm64.zip) (M1 and later) or [Intel](https://github.com/Psychoboy/PenguinTwitchBot/releases/latest/download/PenguinTwitchBot-macOS-x64.zip).
2. Unzip it into a folder of its own, such as `PenguinTwitchBot` in your home folder.
3. macOS blocks apps that aren't signed by a registered developer, and this one isn't. Open **Terminal** and allow it:

   ```bash
   xattr -dr com.apple.quarantine ~/PenguinTwitchBot
   ```

4. Start it:

   ```bash
   cd ~/PenguinTwitchBot && ./PenguinTwitchBot
   ```

Your browser opens the setup page. If it doesn't, go to `http://localhost:5000`. The bot runs until you close the Terminal window or press `Ctrl+C`.

**Next:** [Set up the bot](/start/setup)

::: info
macOS gets the least testing of all the versions. If something doesn't work, please [tell us](/help/report-a-bug).
:::
