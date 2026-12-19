# Triggers & Sub-Actions

### Triggers

An action runs when **any** of its triggers fires.

- **Chat**: A command or a keyword. Make it first under **Commands**.
- **Twitch**: Follows, subs, gifts, cheers, raids, channel points, custom Power-ups, ads, going live. Use the limits to react only to some, such as raids of 10 or more. Leave a limit empty for no limit.
- **Timer Group**: A repeating timer.
- **Games and fishing**: Wins, losses, catches and round results. **Set Up Automation** on a game's page makes the action for you.

> [!TIP]
> Someone gifting 20 subs also fires **Channel Subscribe** 20 times. Turn on **Exclude gifted subs** there.

> [!NOTE]
> **Chat Notification** never runs until you choose at least one Notice Type.

### Sub-Actions

They run from top to bottom. Each can create variables for the ones below it.

- **Logic: If/Else** chooses between two lists of steps. Save it first, then edit its branches.
- **Break** stops the action.
- **Execute Action** starts another action and doesn't wait for it.
- **Manage Points** with **Remove**, as the first step, charges for a command.

### Variables

Click **Available Variables** to see what you can use, and click one to copy it.

- `%user%` is the viewer, `%args%` is what they typed, `%target%` is the first word of it.
- `%random(1, 100)%` is a random number.
- `$math(%bits% * 2)$` does a sum. It needs the `$` at both ends.
