# Chat Templates & Game Messaging

PenguinTwitchBot allows full customization of every chat message sent during mini-game execution, from countdown announcements to dramatic win and loss outcomes.

## Dynamic Placeholders

Each message has its own placeholders. These are the main ones:

| Game | Placeholders |
| :--- | :--- |
| Gamble | `{Name}`, `{Rolled}`, `{Points}`, `{PointType}`, `{MinBet}`, `{MaxBet}`, `{jackpot}`, `{Command}` |
| Heist | `{Name}`, `{Command}`, `{MinBet}`, `{MaxBet}`, `{PointType}`, `{Caught}`, `{Survivors}`, `{Payouts}`, `{SurvivorsCount}`, `{CaughtCount}` |
| FFA | `{Name}`, `{Points}`, `{Cost}`, `{PointType}`, `{CommandName}` |
| Defuse | `{Name}`, `{Wire}`, `{Wires}`, `{Cost}`, `{Points}`, `{PointType}` |
| Roulette | `{Name}`, `{Rolled}`, `{WonPoints}`, `{TotalPoints}`, `{TotalBet}`, `{MaxBet}`, `{MaxAmount}`, `{PointsName}` |

A placeholder only works in messages that use it. For example, Heist's `{Survivors}` is filled in when the survivors are announced, not when the heist starts. The default text of each message shows which ones it supports.

## Formatting Best Practices

- **Keep Messages Concise**: Busy Twitch chats scroll rapidly; short, punchy messages with channel emotes are easier for viewers to read.
- **Tone & Roleplay**: Customize messaging to match your stream aesthetic (e.g. pirate raid heist, cyberpunk hacker defuse, space arena FFA).
- **Emotes**: You can include any Twitch global, channel, or third-party (BTTV/7TV) emote text in your templates.

