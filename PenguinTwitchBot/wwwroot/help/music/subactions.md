# Music Sub-Actions & Triggers

Integrate your music player with chat commands, channel points, and automated actions.

---

### Commands & Moderation Controls

- **`!sr <url or title>`**: Allow viewers to request songs by YouTube URL, video ID, or search query.
- **`!song` / `!currentsong`**: Display the currently playing song title and artist in chat.
- **`!skip` / `!voteskip`**: Viewers vote to skip the current track.
- **`!veto`**: Moderators skip the current track straight away.
- **`!pause`**: The streamer pauses the player, or resumes it if it's already paused.

---

### Trigger Integration: `BannedSongRequest`

- When a viewer attempts to request a song that is listed on your **Banned Songs** list, the bot fires the `BannedSongRequest` trigger (`TriggerTypes.BannedSongRequest`).
- You can attach an Action to this trigger with Sub-Actions to:
  - Send a chat message warning the user.
  - Refund channel points (if requested via redemption).
  - Play an alert or sound effect.
- **Available Variables**:
  - `%user%` / `%displayname%`: Viewer who requested the banned song.
  - `%banned_song_title%`: Title of the banned song.
  - `%banned_song_id%`: YouTube video ID.
  - `%banned_song_url%`: Link to the song.
  - `%banned_song_reason%`: Ban reason.
  - `%banned_song_banned_by%`: Who banned the song.
  - `%banned_song_request%`: What the viewer typed.

