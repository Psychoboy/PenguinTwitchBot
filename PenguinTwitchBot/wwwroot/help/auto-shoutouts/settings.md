# Settings & Clip Themes

The **Settings & Clip Theme** tab controls every shoutout, both automatic ones and `!so`. Clips requested with `!watch` use the same overlay theme.

## Shoutout Behavior

| Setting | What it does |
| :--- | :--- |
| **Auto shoutout cooldown** | How long before the same streamer is automatically shouted out again. `!so` ignores it. |
| **Send chat message** | Turn off to play clips without posting in chat. |
| **Send Twitch shoutout** | Also sends Twitch's own shoutout. Twitch limits these to one every 2 minutes, and one an hour per streamer. |
| **!so plays a clip** | Whether the command plays a clip. Automatic shoutouts use each streamer's own clip setting. |
| **!so uses AI** | Applies to streamers who are not in your list. Listed streamers use their own AI setting. |
| **Default message** | Sent when there is no AI or custom message. Supports `(name)` and `(game)`. |
| **Unknown game text** | Replaces `(game)` when the streamer has no category set. |

## Clip Selection

- **Featured first** plays a random featured clip, or any clip if the streamer has no featured ones.
- **Random clip** picks from all of the streamer's top clips.
- **Most viewed clip** plays the same top clip until another one overtakes it.
- **Prefer clips from the last (days)** uses older clips only when there are no recent ones.
- **Maximum clip length** always applies. If every clip is too long, no clip plays.

## Clip Themes

**Active theme** is the one used on stream. Choose **Random** for a different theme on each clip, including your own.

**Theme to customize** picks the theme you are editing. Built-in themes can be edited and put back with **Reset to Default**. Use **Duplicate Theme** to make your own from any theme, then give it a name and a base style.

| Section | What you can change |
| :--- | :--- |
| **Look** | Accent color, frame color, corner radius, entrance animation and progress bar. |
| **Intro & Outro Media** | A video, image or GIF from the Media Library to play before and after the clip. |
| **Caption** | Text, color, font and size. Supports `(name)`, `(game)` and `(title)`. |
| **Avatar & Game Art** | Show or hide each one, and set its size and corner. |

### Intro & Outro Media

- Videos play to the end, up to 30 seconds. Images and GIFs show for the number of seconds you set.
- Transparent WebM videos work well as stingers.
- Media is the same size as the clip unless **Fill the whole overlay** is on.
- If a file is missing or cannot play, it is skipped and the clip still plays.
- `!stop` also stops intro and outro media.

The preview uses the real overlay with sample artwork. Nothing changes on stream until you press **Save Settings**. Saved changes apply from the next clip.
