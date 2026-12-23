# Shoutouts

Send your viewers to another streamer, with a chat message, Twitch's own shoutout and one of their clips on your overlay.

Find everything under **Community → Auto Shoutouts**.

## Shout someone out

VIPs and above can type `!so name` or `!shoutout name`. The bot:

1. Posts a message with their name, what they last played and their link
2. Plays one of their clips, if you have the **Clips** widget on your [overlay](/features/overlay-editor)
3. Sends Twitch's own shoutout, if you're live. Twitch allows one every 2 minutes, and one an hour for the same streamer. If it's too soon, only this part is skipped

`!watch` followed by a clip's address plays any clip on your overlay. `!stop` stops it.

### Do more on a shoutout

Add an action with the **Shoutout** trigger, under **Chat & Commands**, to do more every time the bot shouts someone out. It runs after `!so`, `!shoutout` and automatic shoutouts, even when Twitch's own shoutout is skipped. It gives you:

| Variable | What it is |
|---|---|
| `%ShoutoutUser%` / `%ShoutoutDisplayName%` | Who was shouted out |
| `%ShoutoutUserId%` | Their Twitch user ID |
| `%ShoutoutGame%` | What they last streamed |
| `%ShoutoutAvatarUrl%` | Their profile picture. Use it as an image anywhere, such as in an **Emote Effect** step to rain their face |
| `%ShoutoutSource%` | `command` for `!so` or `!shoutout`, `auto` for an automatic shoutout |

`%user%` is whoever typed `!so`, or the streamer themselves for an automatic shoutout. For example, an **Emote Effect** step with Spell Text `%ShoutoutDisplayName%` writes their name on screen.

## Automatic shoutouts

Click **Add Shoutout** and enter a streamer's name. While you're live, they get a shoutout the first time they chat. After that they have to wait for the [cooldown](#settings), which is 12 hours unless you change it.

**Add Team Members** adds people from your Twitch teams in one go.

For each streamer, choose:

| Setting | What it does |
|---|---|
| Use AI generated shoutout | An AI writes the message from their title, game and bio. Needs [OpenAI](/reference/integrations) |
| Additional AI Prompt | Tells it more, such as "We've been co-op partners since 2019" |
| Message | Your own message, if you don't use AI, or if the AI fails |
| Auto play clip | Plays a clip too |

To shout out everyone who raids you, use an action with the **Channel Raid** trigger and an **Execute Default Command** step: `so` with `%name%`.

## Settings

On the **Settings & Clip Theme** tab:

| Setting | What it does |
|---|---|
| Auto shoutout cooldown (hours) | How long before the same streamer gets another automatic one. 12 at first, up to 720. `!so` ignores it |
| Send chat message | Off plays clips without a message |
| Send Twitch shoutout | Twitch's own shoutout |
| !so plays a clip | Automatic ones use each streamer's own setting |
| !so uses AI | For streamers who aren't in your list |
| Default message | Can use `(name)` and `(game)` |
| Unknown game text | Used for `(game)` when they have no category |

### Which clip plays

- **Featured first, then any:** one of their featured clips at random, or any clip if they have none
- **Random clip:** any of their top clips
- **Most viewed clip:** always their top one

**Prefer clips from the last (days)** uses older clips only if there are no newer ones. Clips longer than **Maximum clip length** are never played, so if all of them are too long, nothing plays.

## Change how clips look

Choose an **Active theme**, or **Random** for a different one each time. Edit a built-in theme, or use **Duplicate Theme** to make your own.

| Section | What you can change |
|---|---|
| Look | Colors, corners, how it appears and the progress bar |
| Intro & Outro Media | A video, picture or GIF from your Media Library before and after the clip |
| Caption | Text with `(name)`, `(game)` and `(title)`, and its color, font and size |
| Avatar & Game Art | Show them or not, their size and corner |

- Intro and outro videos play for up to 30 seconds. WebM videos with transparency work well.
- If a file is missing, it's skipped and the clip still plays.

The preview uses made-up artwork. Nothing changes on stream until you click **Save Settings**, and then it applies from the next clip.
