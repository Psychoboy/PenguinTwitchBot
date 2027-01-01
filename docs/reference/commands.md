# Built-in commands

Every command that comes with the bot. You can rename each one, turn it off, or change who can use it, how often and what it costs, under **Commands → Default Commands**. [How](/actions/commands#default-commands).

**Who** is the lowest rank that can use it. The ranks and cooldowns here are the defaults, and you can change them all. Cooldowns are for each viewer, unless it says otherwise. Your own commands are separate: [make one](/guides/first-command).

## Points

A point type called Points has `!getpoints`, `!addpoints` and so on. Each type has its own, and you can rename them. [Point commands](/features/points#commands)

| Command | Who | What it does |
|---|---|---|
| `!loyalty` | Everyone | Your points, watch time and messages |
| `!top10`, `!top5` | Everyone | The most points |
| `!toptime` | Everyone | The most watch time |
| `!loudest` | Everyone | The most messages |
| `!toptournaments` | Everyone | The top 3 in the fishing tournament that's running |
| `!addactive 100` | Streamer | Gives points to everyone active |
| `!modspam` | Moderators | Gives active viewers random points for a while. Cooldown: 20 minutes for everyone |

## Chat games

[How they work](/features/chat-games)

| Command | Who | Default cooldown |
|---|---|---|
| `!gamble 100` | Everyone | 3 minutes |
| `!jackpot` | Everyone | |
| `!slots`, `!slot` | Everyone | 10 minutes |
| `!heist 100` | Everyone | 5 minutes between heists |
| `!roulette 100` | Everyone | 20 minutes |
| `!duel name 100` | Everyone | 10 minutes |
| `!accept`, `!deny` | Everyone | |
| `!steal name` | Everyone | 5 minutes |
| `!ffa` | Everyone | 5 minutes between games |
| `!defuse red` | Everyone | 10 seconds |
| `!roll`, `!dice` | Everyone | 3 minutes |
| `!first` | Everyone | Once each stream |
| `!resetfirst` | Streamer | |

## Overlay games

These are off until you [turn them on](/guides/games).

| Command | Who | What it does |
|---|---|---|
| `!drop` | Everyone | [Parachute Drop](/reference/features/drop-games/parachute) |
| `!droplets` | Moderators | Drops obstacles on them |
| `!plinko` | Everyone | [Plinko](/reference/features/drop-games/plinko) |
| `!balloon`, `!float`, `!ascent` | Everyone | [Balloon Ascent](/reference/features/drop-games/balloon) |
| `!balloonhazards` | Moderators | Sends hazards at the balloons |
| `!golf`, `!putt`, `!chip`, `!swing` | Everyone | [Golf](/reference/features/drop-games/golf) |
| `!ball` | Everyone | Shows where your golf ball is. Add a name for someone else's |
| `!race`, `!racing`, `!kart`, `!grandprix` | Everyone | [Joins a race](/reference/features/drop-games/racing) |
| `!timetrial`, `!tt` | Everyone | Drives a lap alone |
| `!platform`, `!platform 3` | Everyone | Hops on a pad in [Platforms Roulette](/reference/features/drop-games/platform). Moderators can add `start`, `go` or `stop` |
| `!starship` | Everyone | [Starship Expedition](/reference/features/starship/overview). Moderators can start and stop it |
| `!sj`, `!sv 2` | Everyone | Joins the voyage, or votes |
| `!joinclaw` | Everyone | Enters the [UFO claw](/features/ufo-claw) |
| `!gamestats`, `!gametop golf` | Everyone | Your [results](/guides/games#scores-and-records), or the best players of a game |
| `!gamenight` | Everyone | The [game night](/guides/games#run-a-game-night) standings. Moderators can add `start` and a name, or `end` |
| `!emoterain Kappa`, `!emotetext HYPE`, and the others | Moderators | Plays an [emote effect](/features/emote-effects#effects) with the emotes in the message |
| `!emoteclear` | Moderators | Clears the [emote effects](/features/emote-effects) overlay |
| `!join` | Everyone | Enters the [viewer wheel](/features/wheel) |
| `!showwheel 1`, `!spinwheel`, `!hidewheel` | Streamer | Controls the prize wheel |
| `!opennamewheel`, `!shownamewheel`, `!closenamewheel`, `!spinnamewheel` | Streamer | Controls the viewer wheel |
| `!chatmode quiet`, `normal` or `blitz` | Moderators | [How often games start](/guides/games#keep-chat-readable) |
| `!quietmode`, `!blitzmode` | Moderators | Shortcuts for the same |

## Fishing

[How it works](/features/fishing)

| Command | Who | What it does |
|---|---|---|
| `!fish` | Everyone | Casts |
| `!fishstats`, `!fishgear`, `!fishdex` | Everyone | Your stats, gear and collection |
| `!fishrepair` | Everyone | Repairs your gear |
| `!fishgoals` | Everyone | Your [goals](/features/fishing#goals) and streak |
| `!fishfrenzy` | Everyone | Shows the frenzy. Moderators can start one |
| `!fishtourney`, `!blitz` | Everyone | Shows the tournament. Moderators can start one |

## Music

[How it works](/features/music)

| Command | Who | What it does |
|---|---|---|
| `!sr song` | Everyone | Requests a song |
| `!song`, `!currentsong` | Everyone | What's playing |
| `!nextsong`, `!lastsong` | Everyone | The next song, or the last one |
| `!skip`, `!voteskip` | Everyone | Votes to skip |
| `!wrongsong`, `!wrong song` | Everyone | Removes your last request |
| `!priority` | Everyone | Moves your request to next. Cooldown: 30 minutes |
| `!veto` | Moderators | Skips right away |
| `!pause` | Streamer | Pauses or resumes |
| `!stealsong` | Streamer | Saves the song to your playlist |
| `!loadpl name`, `!importpl name file` | Streamer | Switches or imports a playlist |

## Giveaways

[How they work](/features/giveaways)

| Command | Who | What it does |
|---|---|---|
| `!enter 10` | Everyone | Enters with that many tickets |
| `!entries` | Everyone | Your entries |
| `!open`, `!close`, `!draw` | Streamer | Runs the giveaway |
| `!setprize text` | Streamer | Changes the prize |
| `!resetdraw` | Streamer | Starts over |

## Chat and community

| Command | Who | What it does |
|---|---|---|
| `!quote`, `!quote 12` | Everyone | Shows a [quote](/features/community#quotes) |
| `!addquote text`, `!delquote 12` | Moderators | Adds or deletes one |
| `!so name`, `!shoutout name` | VIPs | [Shouts out](/features/shoutouts) a streamer |
| `!watch link` | VIPs | Plays a clip on your overlay |
| `!stop` | Everyone | Stops the clip |
| `!raid name` | Streamer | Starts a raid |
| `!lastseen name` | Everyone | When someone was last here |
| `!lurk` | Everyone | Counts you as active for an hour. It doesn't reply |
| `!vanish` | Everyone | Deletes your last message |
| `!say text` | Everyone | Reads it [aloud](/features/voices) |
| `!weather place` | Everyone | The weather. Needs a [key](/reference/integrations) |
| `!scai question` | Subscribers | Answers questions about Star Citizen. Cooldown: 1 minute. Needs [OpenAI](/reference/integrations) |

## Counters

| Command | Who | What it does |
|---|---|---|
| `!death` | Everyone | Shows the deaths in this game |
| `!death +`, `-`, `reset`, `set 5` | Moderators | Changes the count |
| `!setdailyvalue 5` | Streamer | Sets the daily counter |
| `!setdailycountertext text` | Streamer | Changes its text |

For counters of your own, see [Counters](/actions/counters).

## Alerts and sounds

| Command | Who | What it does |
|---|---|---|
| `!pausealerts`, `!resumealerts` | Streamer | Holds back alerts, then plays them |
| `!addaudiocommand` | Streamer | Adds an [audio command](/actions/commands#audio-commands) |
| `!enableaudiocommand`, `!disableaudiocommand` | Streamer | Turns one on or off |
| `!refreshaudiocommands` | Streamer | Loads them again |

## Turn off the ones you don't want

Commands like `!stop`, `!say` and `!join` might clash with another bot. Under **Default Commands**, turn them off or rename them. Viewers only see the enabled ones on your [commands page](/actions/commands#your-public-commands-page).
