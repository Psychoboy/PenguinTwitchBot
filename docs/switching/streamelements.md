# From StreamElements

StreamElements runs on its own servers. This bot runs on your computer, so it's only in your chat while that computer is on. In return, your data is yours and you get more to automate.

This bot has no tipping page or merch store. If you use those, keep StreamElements for them.

## Where things are

| StreamElements | PenguinTwitchBot |
|---|---|
| Custom commands | **Create from Recipe → Chat command reply** |
| `!command add` in chat | Commands are made in the dashboard |
| Command level, cooldown | **Commands → Action Commands** |
| Timers | **Create from Recipe → Timed announcements** |
| Chat alerts, AlertBox | [Alerts](/guides/alerts) |
| Overlay editor | **Stream Tools → Overlay Editor** |
| Loyalty points | [Points](/guides/points) |
| Stream store | Commands or channel point rewards that cost points |
| Raffle, roulette, slots, duel | [Games](/guides/games) and [raffles](/guides/raffles) |
| Giveaways | **Giveaways** |
| Spam filters | **Community → Blacklist**, and Twitch's AutoMod |
| Quotes, counters | **Community → Manage Quotes**, **Actions → Counters** |
| Custom widgets | Not supported. Add them to OBS as their own browser source |

## Variables

| StreamElements | PenguinTwitchBot |
|---|---|
| `$(user)`, `$(sender)` | `%user%` |
| `$(touser)` | `%targetorself%` |
| `$(1)` | `%target%` |
| `$(1:)` | `%args%` |
| `$(random.1-100)` | `%random(1, 100)%` |
| `$(count)` | A [counter](/reference/features/actions/counters-overview) |
| `$(customapi url)` | An **External API** step |

## Moving over

1. [Install the bot](/start/) and finish setup.
2. Add the **Stream alerts** starter pack and put the overlay in OBS next to your current one.
3. Turn off the same alerts in StreamElements once you're happy with the new ones, so they don't appear twice.
4. Copy your commands across, then delete each one in StreamElements.
5. Set up [points](/guides/points). There's no import, but for your regulars you can type `!setpoints name 5000`.
6. When nothing is left, remove the StreamElements bot from your channel.

*Checked on 15 December 2026 against the [StreamElements documentation](https://docs.streamelements.com/chatbot).*
