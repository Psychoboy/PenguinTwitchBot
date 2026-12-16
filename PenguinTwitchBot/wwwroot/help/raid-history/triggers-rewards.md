# Raid Triggers & Reward Systems

Automate stream responses and reward raiders using EventSub triggers and integrated loyalty systems.

---

### Twitch Event Trigger: `ChannelRaid`

Under **Actions & Triggers**, you can configure an automated action triggered whenever another creator raids your stream.

- **Trigger Name**: `ChannelRaid`
- **Filtering Options**:
  - `MinViewers`: Only execute actions if raid exceeds a minimum viewer count.
  - `MaxViewers`: Cap execution to raids below a viewer threshold.
- **Available Variables**:
  - `%UserId%`: Twitch user ID of the raiding creator.
  - `%Name%`: Raider's Twitch login name.
  - `%DisplayName%` / `%User%`: Raider's display name.
  - `%NumberOfViewers%` / `%Viewers%`: Total number of viewers participating in the raid.

#### Example Use Cases
- Play a custom sound effect or alert video using an OBS sub-action.
- Post a customized shoutout message in chat welcoming the raider and their community.
- Display a dynamic alert banner on your stream overlay.

---

### Outgoing Raid Commands

- **Chat Command**: `!raid <channel>`
  - Initiates a Twitch raid targeting the specified channel.
  - Automatically records the raid in your outgoing raid history once finalized.

---

### Raid Rewards

[Raid Rewards](/settings/raidrewards) pays your viewers for joining you when you raid another channel. Viewers who were watching before the raid post your chosen message in the raided channel's chat within the time window, and earn points once per raid.

It doesn't pay people who raid you. To reward an incoming raider, add a **Manage Points** sub-action to an action with the `ChannelRaid` trigger.
