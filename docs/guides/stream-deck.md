# Stream Deck and scripts

Press a button, and the bot runs an action or a command: start a raffle, add a death, switch to your break scene and tell chat about it.

There are two ways to do it:

| | Run an [action](/actions/) | Run a command |
|---|---|---|
| **Best for** | Anything you've made yourself | Built-in commands, such as `!death +` |
| **Address** | Each action has its own | Always `/commands` |
| **Method** | `POST` | `PUT` |
| **If it can't run** | The button shows a warning | The button still shows a tick |

If you can choose, run an action.

You can also use any other program that sends web requests, such as Streamer.bot, a macro pad or [a script](#without-a-plugin).

## What you need

- The bot running.
- A Stream Deck with Stream Deck software 6.4 or later, on Windows or macOS.
- The free **Web Requests** plugin by datagram. [Get it from the Elgato Marketplace](https://marketplace.elgato.com/product/web-requests-d7d46868-f9c8-4fa5-b775-ab3b9a7c8add), and click **Open Stream Deck** to install it.

The Stream Deck's own **Website** button can't do this. It can't send the key that the bot asks for.

## Your key

The bot only listens to requests that carry your key, called `webauth`. Setup made one for you.

The easy way to get it:

1. In the dashboard, open **Actions → Manage Actions** and choose any action.
2. Open the menu next to **Cancel** and choose **API URL**.
3. Click the copy button next to **Header (name:value)**.

You now have a line that looks like `webauth:a1b2c3…`, ready to paste.

Only the streamer sees it here. It's also in `appsettings.secrets.json` in the bot's folder.

::: danger Treat it like a password
Anyone who has this key and can reach your bot can run anything on it, as you. Don't show the **API URL** window, or the button's settings, on stream.
:::

## Run an action

1. In the dashboard, open **Actions → Manage Actions** and choose the action. Choose **API URL** from its menu.
2. Copy the **URL (by ID)**. It keeps working if you rename the action.
3. In the Stream Deck software, find **Web Requests** in the list on the right and drag **HTTP Request** onto a key.
4. Fill in:

   | Field | Value |
   |---|---|
   | **Title** | Whatever you like, such as `Break` |
   | **URL** | The address you copied, such as `http://localhost:5000/actions/0f8e…` |
   | **Method** | `POST` |
   | **Content Type** | Leave empty |
   | **Headers** | `webauth:your-key` |
   | **Body** | Leave empty |

5. Press the key. A tick means the bot accepted it. A yellow triangle means it didn't: see [It doesn't work](#it-doesn-t-work).

The action needs no trigger. It runs as you, so `%user%` is your channel name.

::: tip Test it first
Click **Test** in the dashboard before you set up the button. If the action is **Online Only**, the button shows a tick but nothing happens while you're offline.
:::

### Send extra information

Anything after a `?` in the address becomes a variable in the action. One action can then do different things on different keys:

```text
http://localhost:5000/actions/YOUR-ACTION-ID?game=Hades&goal=Win%203%20runs
```

The action can use `%game%` and `%goal%`:

```text
Now playing %game%. Goal: %goal%
```

- Join several with `&`.
- Write spaces as `%20`, and `&` inside a value as `%26`.
- To run it as somebody else, add a second line in **Headers**, such as `user:SomeViewer`.

## Run a command

This is like typing the command in chat. It works with default commands, your own commands, audio commands, points commands and aliases.

Drag **HTTP Request** onto a key and fill in:

| Field | Value |
|---|---|
| **URL** | `http://localhost:5000/commands` |
| **Method** | `PUT` |
| **Content Type** | Leave empty |
| **Headers** | Three lines, as below |
| **Body** | Leave empty |

```text
webauth:your-key
user:yourchannel
message:!death +
```

- `user` is who runs it. Use your channel name.
- `message` is the command as you'd type it, **with** the `!`.

The bot answers in chat as usual.

### Good to know

- You can use any command, whatever its rank. Cooldowns still apply, and so does a list of specific users.
- You always get a tick if the key is right, even if the command doesn't exist, is turned off or is cooling down. Watch chat the first time.
- Commands that look up **your own** points or profile may not work, because the request has your name but not your Twitch ID. Name somebody instead, such as `!addpoints ninja 100`.
- Emoji and letters such as `é` can't be sent in `message`. Put the text in an action and run that.
- It only runs commands. To say something in chat, make an action with a **Send Message** step.

## Buttons to try

| Button | How |
|---|---|
| **Add a death** | Command: `!death +` |
| **Add to a counter** | Command: `!wins +`, or an action with a [Counter](/actions/sub-actions#counter) step set to **Increment** |
| **Shout out the last raider** | Action: a **Channel Raid** action saves `%name%` with [Set Global Variable](/actions/sub-actions#set-global-variable). The button's action loads it and runs the `so` command |
| **Start a parachute round** | Action with a [Start Parachute Session](/actions/game-sub-actions#start-parachute-session) step |
| **Skip the song** | Command: `!veto`. `!skip` is only a vote |
| **Break time** | Action: set the OBS scene, send a message, and start a countdown with [Overlay Timer - Start](/actions/sub-actions#overlay-timer-start) |
| **Pause a reward** | Action with a [Set Channel Point Paused State](/actions/sub-actions#set-channel-point-paused-state) step |
| **Quiet mode** | Action that turns a [timer](/actions/timers) off. Make a second one to turn it back on |

**One key, two states.** Drag the Stream Deck's **Multi Action Switch** onto a key. Put the "on" request in the first list and the "off" request in the second, and each press changes between them.

**Several things at once.** It's easier to put all the steps in one action than to use a Stream Deck **Multi Action**. The steps then run in order, and you can start the same action from chat too.

## The Stream Deck is on another computer

Change `localhost` to the address of the computer the bot runs on, such as `http://192.168.1.20:5000`. Allow the bot through that computer's firewall, as described in [Open it from other devices](/running/network).

Don't open the port to the internet without HTTPS. Your key would be sent where others could read it.

## Without a plugin

Any program that can send a web request works. Here it is with `curl`, which comes with Windows, macOS and most Linux systems.

**Run an action:**

```bash
curl -X POST "http://localhost:5000/actions/Break%20time" -H "webauth: YOUR_KEY"
```

You can use the action's name, as here, or its ID. Names break if you rename the action.

**Run a command:**

```bash
curl -X PUT "http://localhost:5000/commands" -H "webauth: YOUR_KEY" -H "user: yourchannel" -H "message: !death +"
```

### Put it on a key

**Windows:** save this as `break.bat`, then add a **System → Open** key and choose the file. In a `.bat` file, every `%` is written twice.

```bat
@echo off
curl -X POST "http://localhost:5000/actions/Break%%20time" -H "webauth: YOUR_KEY"
```

**macOS:** save the `curl` line in a file called `break.command`, with `#!/bin/bash` as its first line. Run `chmod +x break.command` in Terminal, then open it with a **System → Open** key.

**Linux:** use the `curl` line as the command in whichever Stream Deck program you have.

## It doesn't work

Try the `curl` line above with `-i` added. The first line of the answer tells you what's wrong.

| Answer | What it means | What to do |
|---|---|---|
| `202` | The action is in its queue | If nothing happens, look in [History](/actions/queues-and-history#history) |
| `200` | The command was received | If nothing happens, check the command's name, cooldown and whether it's turned off |
| `400` | Something is missing | Add the `webauth` header. Commands also need `user` and `message` |
| `403` | The key is wrong | Copy it again. Running setup again keeps it, but a fresh install makes a new one |
| `404` | There's no action with that name or ID | Copy the address again |
| `405`, or a tick but nothing happens | Wrong method | Use `POST` for actions and `PUT` for commands. `GET` opens a web page instead, which looks like it worked |
| `409` | The action is turned off | Turn on **Enabled** |
| Can't connect | The bot isn't running, or the address is wrong | Open the same address, up to `:5000`, in a browser |

If `curl` works but the key doesn't, check the **Headers** box: one per line, a colon after each name, and no quotes.
