# Banned Song Trigger & Automation

Whenever a viewer attempts to request a banned song via chat commands (`!sr`) or channel point redemptions, the bot rejects the request and automatically triggers automation rules.

---

### Trigger: `BannedSongRequest` (`Song.BannedRequest`)

Under **Actions & Triggers**, you can bind customized actions whenever a banned track is submitted:

- **Trigger Name**: `Banned Song Requested` (`BannedSongRequest`)
- **System Event**: Fired immediately when input video ID matches a record in the banned songs repository.
- **Available Variables in Actions**:
  - `%user%` / `%displayname%`: Viewer who requested the banned song.
  - `%banned_song_title%`: Title of the banned song.
  - `%banned_song_id%`: YouTube video ID.
  - `%banned_song_url%`: Link to the song.
  - `%banned_song_reason%`: Ban reason.
  - `%banned_song_banned_by%`: Who banned the song.
  - `%banned_song_request%`: What the viewer typed.

---

### Suggested Action Configurations

1. **Moderation Feedback**:
   - Add a **Send Message** sub-action: `"@%user%, that song has been banned from stream requests! (Reason: %banned_song_reason%)"`
2. **Keep a Record**:
   - Add a **Write File** sub-action with the viewer and the song: `%user%: %banned_song_title%`
3. **Sound/Visual Effect**:
   - Trigger a buzzer sound effect or play an OBS overlay animation to poke fun at the denied request.

