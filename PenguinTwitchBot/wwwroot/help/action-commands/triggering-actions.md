# Action Commands

An action command starts an action.

1. Click **New Action Command** and name it, without `!`.
2. In [Manage Actions](/actions/manage), add a **Chat Command** trigger to the action and choose it.

### Settings

- **User Min / Max**: How long one viewer waits before using it again. With a maximum, the wait is random between the two.
- **Global Min / Max**: How long everyone waits.
- **Minimum Rank**: Higher ranks can use it too.
- **Specific Ranks Allowed**: Only these exact ranks.
- **Point Cost**: Taken each time the command runs. Choose a **Point Type** too, or it's free.
- **Exclude from UI**: Hides it from your public commands page.
- **Source Only**: Ignores people typing it in other channels during a shared chat.

### Variables

`%user%`, `%args%` (everything typed after the command), `%args_0%` (the first word), `%target%` (the same, without `@`) and `%targetorself%`.
