# Keywords

A keyword starts an action when it appears in a message, with no `!`. Make it here, then add a **Chat Keyword** trigger to an action.

- Plain text matches anywhere, so `gg` also matches "bigger".
- Turn on **Is Regex** to be exact: `\bgg\b` is the whole word, `^gg$` is the whole message, `^hello` is the start of one.
- Try it under **Test Message** before you save.
- Set a global cooldown, or a popular word will flood your chat.

Messages that start with `!` are ignored. If several keywords match, only the first one runs.
