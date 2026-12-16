# From Streamlabs Chatbot

Like Streamlabs Chatbot, this bot runs on your own computer and keeps your data there. The main difference is that you control it from a browser, and that commands are part of [actions](/guides/first-command#what-an-action-is), which can do more than reply.

## Where things are

| Streamlabs Chatbot | PenguinTwitchBot |
|---|---|
| Commands | **Create from Recipe → Chat command reply** |
| Command permission, cooldown | **Commands → Action Commands** |
| Command cost | **Check Points** and **Manage Points** steps in the action |
| Timers | **Create from Recipe → Timed announcements** |
| Sound effects | **Create from Recipe → Sound command** |
| Currency | [Points](/guides/points) |
| Minigames | **Games → Chat Games** |
| Giveaway | **Giveaways** |
| Song request | [Song requests](/guides/song-requests) |
| Quotes | **Community → Manage Quotes**, or `!addquote` in chat |
| Counters | **Actions → Counters** |
| Notifications | [Alerts](/guides/alerts) |
| Python scripts | Actions, including steps that call web addresses |

## Variables

| Streamlabs Chatbot | PenguinTwitchBot |
|---|---|
| `$username` | `%user%` |
| `$targetname`, `$arg1` | `%target%` |
| `$tousername` | `%targetorself%` |
| `$msg` | `%args%` |
| `$randnum(1,100)` | `%random(1, 100)%` |
| `$count` | A [counter](/reference/features/actions/counters-overview) |
| `$readapi(url)` | An **External API** step |

## Moving over

1. [Install the bot](/start/) and finish setup. You can sign in with the same bot account.
2. Copy your commands across, changing the variables. If you have many, start with the ones people use.
3. Rebuild your timers.
4. Set up [points](/guides/points). There's no import, but for your regulars you can type `!setpoints name 5000`.
5. Close Streamlabs Chatbot when you're done, so both don't reply.

Streamlabs' alert boxes and tipping are separate from Streamlabs Chatbot. You can keep using them in OBS.

*Checked on 15 December 2026 against the [Streamlabs FAQ](https://streamlabs.com/content-hub/post/streamlabs-desktop-chatbot-faqs-troubleshooting) and the [community-maintained parameter list](https://streamlabs-chatbot-doc.readthedocs.io/en/latest/slcb/parameters.html).*
