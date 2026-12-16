# Report a bug

1. Check [Troubleshooting](/help/troubleshooting) and the [open issues](https://github.com/Psychoboy/PenguinTwitchBot/issues) first.
2. [Open a new issue](https://github.com/Psychoboy/PenguinTwitchBot/issues/new/choose) and tell us:
   - what you did, what you expected, and what happened
   - the bot's version, shown at the bottom of the dashboard's menu
   - how you installed it: Windows installer, Linux script, macOS or Docker
   - the lines from the log around that time

## Finding the log

| Installed with | Where |
|---|---|
| Windows, macOS | The `Logs` folder next to the bot; the newest file starting with `error_` |
| Linux script | `~/.local/bin/penguintwitchbot logs` |
| Docker | `docker compose logs` |

You can also watch it in the dashboard under **Configuration → Tools → Updates & Logs**.

::: danger Check before you post
Logs can contain viewer names and web addresses. Remove anything private, and never post `appsettings.secrets.json`. It holds your passwords.
:::

## Found a security problem?

Please don't post it publicly. Use [private reporting](https://github.com/Psychoboy/PenguinTwitchBot/security/advisories/new) on GitHub.

## Have an idea or a question?

Post it in [Discussions](https://github.com/Psychoboy/PenguinTwitchBot/discussions). To help with the code, see [CONTRIBUTING.md](https://github.com/Psychoboy/PenguinTwitchBot/blob/main/CONTRIBUTING.md).
