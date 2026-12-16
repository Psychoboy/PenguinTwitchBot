# Alerts and overlays in OBS

Everything the bot shows on stream fits in one browser source. You arrange it in the dashboard, and OBS shows it.

## 1. Make a layout

On **Getting Started**, **Create a starter overlay** does this for you. To do it yourself:

1. Open **Stream Tools → Overlay Editor** and click **+** next to **Layouts**. Give it a name.
2. Click **Add Widget → Alerts**. Add others if you like, such as **Chat** or **Timer**.
3. Drag them where you want them and click **Save**.

![The overlay editor](/screenshots/overlay-editor.png)

## 2. Add it to OBS

1. In the editor, click the **Copy OBS Browser Source URL** button.
2. In OBS, under **Sources**, click **+ → Browser**, and paste it as the **URL**.
3. Set the size to match your layout, usually `1920` × `1080`.
4. Turn on **Control audio via OBS** if you want alert sounds in the mixer.

Later changes to the layout appear in OBS after you save. You don't need to add it again.

::: warning Keep the address private
It contains a key that identifies your overlay. Don't show it on stream. If it leaks, use the key button in the editor to make a new one, then paste the new address into OBS.
:::

## 3. Make the alerts

The **Stream alerts** starter pack on **Getting Started** makes follow, sub, raid and cheer alerts. To make one yourself:

1. Open **Actions → Manage Actions → Create from Recipe → Twitch event reaction**.
2. Write the chat message, and turn on **Add an overlay alert**. Choose its text, an image or video, and a sound.
3. Click **Add Twitch event trigger** and choose the event, such as a raid. You can limit it, for example to raids of 10 or more viewers.
4. Create it, then click **Test** on the action to see it in OBS.

Upload images, videos and sounds under **Configuration → Tools → Media Library**.

## Let the bot control OBS

To switch scenes, show sources or mute audio from an action, connect the bot to OBS:

1. In OBS, open **Tools → WebSocket Server Settings**, tick **Enable WebSocket server** and copy the password.
2. In the dashboard, open **Configuration → OBS Connections** and add a connection. The address is `ws://localhost:4455` if OBS is on the same computer.
3. Use the OBS steps in any action, or start with the **Show OBS source** recipe.

## Nothing shows up?

See [alerts don't appear](/help/troubleshooting#alerts-don-t-appear-in-obs).

**More:** [Overlay editor](/reference/features/overlay/editor) · [Widgets](/reference/features/overlay/widgets) · [All overlay addresses](/reference/overlays)
