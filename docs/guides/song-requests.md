# Song requests

Viewers type `!sr` with a song name or YouTube link, and it plays in your browser.

## 1. Get a YouTube key

It's free, and takes a few minutes:

1. Open the [YouTube Data API page](https://console.cloud.google.com/apis/library/youtube.googleapis.com) in Google Cloud, create a project, and click **Enable**.
2. Go to **APIs & Services → Credentials → Create Credentials → API key** and copy the key.
3. In the dashboard, open **Configuration → Settings → Integrations → YouTube**, paste it, save, and click **Test Connection**.

YouTube limits how much a free key can do each day. Searching by name uses far more of it than a link does.

## 2. Open the player

Open **Stream Tools → Music Player** and leave it open while you stream. The music plays from that window, so capture its sound in OBS however you capture your browser's.

If nothing starts, click inside the video once. Browsers block sound until you do.

## 3. Add background music

When nobody has requested anything, the bot plays from a playlist. Open **Stream Tools → Music Manager**, import a public or unlisted YouTube playlist, and make it the default.

## Commands

| Command | Who | What it does |
|---|---|---|
| `!sr song` | Everyone | Requests a song |
| `!song` | Everyone | Shows what's playing |
| `!wrongsong` | Everyone | Removes your last request |
| `!skip` | Everyone | Votes to skip |
| `!priority` | Everyone | Moves your request to the front |
| `!veto` | Moderators | Skips right away |
| `!pause` | Streamer | Pauses or resumes |

Ban songs, or stop the same one coming back too soon, in **Music Manager**.

::: warning Music rights
YouTube songs are usually copyrighted. Twitch can mute recordings or act on claims, so play what you have the right to use.
:::

**More:** [Music player](/reference/features/music/player) · [Playlists](/reference/features/music/playlists) · [YouTube error 150](/help/troubleshooting#songs-skip-with-error-150)
