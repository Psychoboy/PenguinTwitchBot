# Music player

Song requests and background music from YouTube. To set it up the first time, follow [Song requests](/guides/song-requests).

Only the streamer can open **Stream Tools → Music Player**, which plays the music. Editors can manage songs in **Stream Tools → Music Manager** while it plays.

## What plays next

1. Songs viewers requested, in order
2. A random song from your playlists that hasn't played yet

When every song in your playlists has played, they all count as new again. **Refresh unplayed songs** does that right away.

## Requests

`!sr` takes a YouTube link, a video ID or a song name. It's refused if the song:

- is longer than 10 minutes, or a live stream
- is already waiting or playing
- is [banned](#ban-songs) or [on cooldown](#stop-repeats)
- can't be played outside YouTube

Each viewer can have 30 songs waiting. This and the 10 minute limit are fixed.

In the **Song Requests** list you can move a song to next, remove it, or ban it. Viewers see the list on the bot's website under **Song Requests**, with the most requested songs.

## Playlists

- **New Playlist** makes an empty one.
- **Import YouTube** copies a public or unlisted YouTube playlist into a new or existing one. Private playlists don't work.
- The star marks your **default playlist**. It always plays.
- Tick other playlists to mix them in. A song that's in two of them counts once.

To add single songs, play them and click **Steal Song**, or type `!stealsong`. That adds the current song to your default playlist. You can do the same from **Recently Played Songs**.

Open a playlist to search it or remove songs.

## Ban songs

Under **Music Manager → Banned Songs**, paste a link, and a reason if you like. You can also ban from the request list or the current song.

A request for a banned song is refused without a message. To reply, make an action with the [Banned Song Request](/actions/triggers#everything-else) trigger:

> @%user% that song is banned here: %banned_song_reason%

## Stop repeats

Under **Music Manager → Song Cooldowns**, turn on **Enable Song Request Cooldowns**. It's off at first.

| Setting | Default | What it does |
|---|---|---|
| Cooldown Duration | 60 minutes | How long before the same song can be requested again, up to a week |
| Exempt Skipped / Vetoed Songs | | A skipped song can be requested again right away |
| Send Chat Response Message | Off | Tells the viewer why. `{0}` is the song and `{1}` is the time left |

You can also add a cooldown to one song by hand, or clear them.

## Commands

Change the names, ranks and cooldowns under **Commands → Default Commands**.

| Command | Who | What it does |
|---|---|---|
| `!sr song` | Everyone | Requests a song |
| `!song` or `!currentsong` | Everyone | What's playing, with a link |
| `!nextsong`, `!lastsong` | Everyone | The next requested song, or the last one |
| `!skip` or `!voteskip` | Everyone | Votes to skip. It always takes three votes |
| `!wrongsong` | Everyone | Removes your last request |
| `!priority` | Everyone | Moves your last request to next. The cooldown is 30 minutes at first |
| `!veto` | Moderators | Skips right away |
| `!pause` | Streamer | Pauses or resumes |
| `!stealsong` | Streamer | Adds the current song to your default playlist |
| `!loadpl name` | Streamer | Switches to another playlist |
| `!importpl name file.txt` | Streamer | Makes a playlist from a text file of links, one on each line, in the bot's `Playlists` folder |

To make priority a channel point reward, or make `!sr` cost points, see [Commands](/actions/commands#point-cost).

## Save your YouTube limit

A free key allows 10,000 units a day. A request by link costs 1, but a search by name costs 100.

Under **Integrations → YouTube** you can give **Song Search Lookup URL** another search service, such as an Invidious server, with `{0}` where the search goes. Then YouTube's search is only needed as a backup, or not at all.

**Problems?** [Songs skip with error 150](/help/troubleshooting#songs-skip-with-error-150) · [Song requests find nothing](/help/troubleshooting#song-requests-find-nothing)
