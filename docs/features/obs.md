# Connect to OBS

Let actions switch scenes, show sources, mute audio and more. You don't need this just to show alerts; those use a [browser source](/guides/alerts).

## Connect

1. In OBS 28 or later, open **Tools → WebSocket Server Settings** and tick **Enable WebSocket server**.
2. Click **Show Connect Info** and copy the password.
3. In the bot, open **Overlays & OBS → OBS Connections** and click **Add Connection**.
4. Enter a name, the address and the password, and save. On the same computer, the address is `ws://localhost:4455`.
5. Click the **test** button next to it.

The bot reconnects by itself when OBS starts.

## OBS on another computer

Use that computer's address, such as `ws://192.168.1.50:4455`. On it, allow port 4455 through the firewall for your private network.

You can add several connections, for example to a gaming PC and a streaming PC. Every OBS step asks which one to use.

If the bot runs in Docker, `localhost` means the container. Use your computer's address instead, or `host.docker.internal` with Docker Desktop.

## What you can do

| Step | Example |
|---|---|
| [Set Scene](/actions/sub-actions#obs-set-scene) | Switch to your break scene |
| [Set Source Visibility](/actions/sub-actions#obs-set-source-visibility) | Show a picture for five seconds |
| [Set Source Mute State](/actions/sub-actions#obs-set-source-mute-state) | Mute your microphone |
| [Set Text](/actions/sub-actions#obs-set-text) | Show the newest follower |
| [Set Media State](/actions/sub-actions#obs-set-media-state) | Play a video from the start |
| [Set Source Filter State](/actions/sub-actions#obs-set-source-filter-state) | Blur your camera |
| [Trigger Hotkey](/actions/sub-actions#obs-trigger-hotkey) | Save a replay |

[All OBS steps](/actions/sub-actions#obs)

The **Show OBS source** [recipe](/actions/#make-an-action) shows a source, waits and hides it again.

## Problems

| What you see | Try this |
|---|---|
| Disconnected, or the test fails | Check that OBS is open, the WebSocket server is on and the port matches |
| Wrong password | Copy it again from **Show Connect Info**. OBS may have made a new one |
| Works on one computer only | Use an address instead of `localhost`, and check the firewall |
| "Not found" in the action's [history](/actions/queues-and-history#history) | Scene and source names must match exactly, with the same capitals |
| Nothing happens | Check that the source is in the scene you named |
