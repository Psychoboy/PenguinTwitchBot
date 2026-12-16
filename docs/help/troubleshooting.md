# Troubleshooting

Two pages in the dashboard find many problems for you: **Getting Started** shows what isn't connected, and **Configuration → Tools → Validation Status** lists broken actions and settings.

## The bot won't start

- **The window closes at once.** Look in the `Logs` folder next to the bot, at the newest file starting with `error_`.
- **It says port 5000 is in use.** The bot is probably already running. Close the other window, or check the system tray and Task Manager for `PenguinTwitchBot`.
- **On a Mac, port 5000 is often taken by AirPlay Receiver.** Turn it off under **System Settings → General → AirDrop & Handoff**.
- **After updating on Linux or macOS,** see [the note about v0.4.4](/running/updating#from-the-dashboard).

## I can't sign in

- **Twitch says redirect_mismatch.** The address in your browser isn't in your Twitch app's redirect URLs. Open the bot at `http://localhost:5000`, or [add the address](/running/network#turn-on-https).
- **It worked before.** [Run setup again](/running/setup-again) and sign in to both accounts.

## The bot doesn't talk

1. Open **Configuration → Settings → Bot Authentication** and click **Test Ping**.
2. Check that the bot's account isn't banned or timed out in your channel, and that it has a verified email address and phone if your chat requires them.
3. Type `/mod your_bot_name` in chat.
4. Still nothing? [Run setup again](/running/setup-again) and sign in to the bot's account. Twitch needs that once for every Twitch app.

## The bot talks but doesn't answer commands

- Open **Configuration → Settings → Bot Authentication** and check that the streamer account is connected.
- Check under **Commands** that the command is enabled, isn't on cooldown, and that you have the rank it needs.
- Some actions are set to run only while you're live.
- Look under **Actions → History** to see whether the action ran, and why it failed.

## Alerts don't appear in OBS

1. Open **Stream Tools → Overlay Editor** and check that the layout has an **Alerts** widget that isn't hidden. Click **Save**.
2. Copy the address again and paste it into the browser source in OBS. If you made a new key, the old address no longer works.
3. Right-click the source in OBS, choose **Interact** or **Properties**, and click **Refresh cache of current page**.
4. Click **Test** on the alert's action. If that works but real events don't, check that the action has a trigger for that event.
5. On the dashboard's home page, click **Resume Alerts** in case alerts are paused.

If OBS is on another computer, replace `localhost` in the address with the bot computer's address.

## Alerts have no sound

Turn on **Control audio via OBS** in the browser source's properties, then check that source in OBS's mixer.

## Viewers don't earn points

- Earning by watching is [off until you turn it on](/guides/points#let-viewers-earn-them).
- Points are only paid while the bot sees you as live. The badge at the top of the dashboard shows this.

## Songs skip with error 150

YouTube or the video's owner doesn't allow that song to play outside YouTube. If it plays on the bot's own computer but not from another one, open the dashboard by the computer's name (`https://my-pc:5001`), not its number.

## Song requests find nothing

Check the YouTube key with **Test Connection** under **Configuration → Settings → Integrations**. If it worked earlier today, you may have used up the free daily limit; it resets at midnight Pacific time.

## Still stuck?

Ask in [Discussions](https://github.com/Psychoboy/PenguinTwitchBot/discussions), or [report a bug](/help/report-a-bug).
