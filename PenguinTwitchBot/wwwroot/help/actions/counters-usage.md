# Counters in Chat & Actions

For a counter with the command `!wins`:

| Type | Result |
| :--- | :--- |
| `!wins` | Shows it |
| `!wins +` or `!wins -` | One step up or down |
| `!wins +5` or `!wins -3` | That many up or down |
| `!wins 42` | Sets it |
| `!wins reset` | Back to the initial value |

In an action, add the **Counter** sub-action. The ones below it can use `%counter_value%`, `%counter_old_value%`, `%counter_display_name%` and `%counter_wins%` (with the counter's own name).

> [!WARNING]
> Stuck at 100? Counter sub-actions added in v0.5.0 or earlier have a minimum of 0 and a maximum of 100. Clear both.
