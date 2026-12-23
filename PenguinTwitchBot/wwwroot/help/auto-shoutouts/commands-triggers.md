# Shoutout Commands

| Command | Who | What it does |
| :--- | :--- | :--- |
| `!so name`, `!shoutout name` | VIPs | Shouts someone out |
| `!watch link` | VIPs | Plays a clip |
| `!stop` | Everyone | Stops the clip |

Twitch allows its own shoutout once every 2 minutes, and once an hour for the same streamer.

To do more on every shoutout, add an action with the **Shoutout** trigger. It runs after `!so`, `!shoutout` and automatic shoutouts, and gives `%ShoutoutUser%`, `%ShoutoutDisplayName%`, `%ShoutoutUserId%`, `%ShoutoutGame%`, `%ShoutoutAvatarUrl%` (their picture, usable as an image) and `%ShoutoutSource%` (`command` or `auto`).
