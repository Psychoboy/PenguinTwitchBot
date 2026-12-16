# Set up the bot

The setup page opens in your browser the first time the bot starts. If it doesn't, go to `http://localhost:5000`. It takes about five minutes.

![The setup page](/screenshots/setup.png)

## 1. Create your Twitch app

Every self-hosted bot needs its own free "app" on Twitch. It's what lets the bot sign in.

1. Open the [Twitch developer console](https://dev.twitch.tv/console/apps/create) and log in with your streaming account. Twitch asks for two-factor authentication if it isn't on yet.
2. Enter any name that isn't taken, such as "YourChannel Bot".
3. Under **OAuth Redirect URLs**, paste the address shown on the setup page. It's usually `http://localhost:5000/redirect`, and it must match exactly.
4. Set **Category** to **Chat Bot** and **Client Type** to **Confidential**, then click **Create**.
5. Click **Manage** next to your new app. Copy the **Client ID** into the setup page, then click **New Secret** and copy that too.

::: warning
Treat the client secret like a password. Don't show it on stream.
:::

## 2. Sign in with your streaming account

Twitch lists what the bot may do, such as reading follows and managing channel point rewards. Click **Authorize**.

## 3. Choose the bot's account

- **A separate account** gives the bot its own name in chat. Twitch may still have you signed in as yourself: choose **Not you?** to switch, or use the link for a private window.
- **Your own account** works too. The bot then chats as you.

## 4. Finish

Click to save and start the bot. Leave the database setting alone unless you already run a PostgreSQL server.

The dashboard opens, with you signed in. If you chose a separate bot account, type `/mod your_bot_name` in your chat so it can moderate and isn't slowed down.

**Next:** [Your first 15 minutes](/start/first-steps)

## If something goes wrong

| What you see | What to do |
|---|---|
| Twitch says **redirect_mismatch** | The redirect URL in your Twitch app differs from the one on the setup page. Copy it again; `http` and `https`, the port and `/redirect` all matter. |
| Twitch doesn't accept the client ID and secret | Create a **New Secret** and copy both again. Making a new secret cancels the old one. |
| You're signed in as the wrong account | Click **Sign in again**, then **Not you?** on Twitch, or use a private window. |
| The page asks for a setup code | It's in the bot's window or log. This keeps other people from setting up your bot. |
| The page only explains how to connect | Open it at `localhost`, through an [SSH tunnel](/running/network#a-remote-server), or at an `https://` address. |

Need to change something later? [Run setup again](/running/setup-again).
