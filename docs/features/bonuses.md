# Loyalty bonuses and raid rewards

Give viewers the bot's points for subscribing, cheering, turning up and joining your raids. These are under **Configuration → Points & Rewards**.

## Subs and cheers

In **Loyalty Bonuses → Loyalty Bonuses (Subs & Bits)**, choose a point type and the amounts:

| Setting | Default | What it does |
|---|---|---|
| Points per Sub | 500 | For each new sub and renewal, whatever the tier |
| Points per Bit | 1 | For each bit cheered. `0.5` gives one point for every two bits |

- **Gifted subs** pay the person who gives them, for every sub. Whoever receives one gets nothing.
- **Anonymous** cheers and gifts earn nothing, because nobody can be paid.
- The same viewer is paid for a sub once in five days, in case Twitch reports it twice.

The bot also thanks people in chat. Change the messages here:

| Message | You can use |
|---|---|
| Sub Message | `{Name}`, `{Details}` (months and streak) |
| Gift Sub Message | `{Name}`, `{Amount}` |
| Gift Sub Total Suffix | `{Total}`. Added when they've gifted more than this before |
| Cheer Message | `{Name}`, `{Amount}` |
| Anonymous Cheer Message | `{Amount}` |

::: tip Already have alerts for these?
If you also made actions for subs and cheers that post in chat, people get two messages. Clear the ones here, or leave the chat step out of your action.
:::

For follows and raids into your channel, make an action with that [trigger](/actions/triggers) and a **Manage Points** step.

## A bonus every stream

**Loyalty Bonuses → Bonus Points** gives viewers a reason to turn up live. They click **Claim Bonus** on your bot's website, on the home page or the Giveaway page, after signing in with Twitch. There's no chat command.

- It only works while you're live, once per viewer each stream.
- The amount is random, between your minimum and maximum.

| Setting | Default | What it does |
|---|---|---|
| Min Amount, Max Amount | 25 and 50 | The range |
| Announce Claims in Chat | On | Tells chat when someone claims |
| Win Message | | Can use `{Name}`, `{Amount}`, `{Total}`, `{PointsName}` |
| Error Message | | Can use `{Name}`, `{PointsName}` |

Viewers need to be able to reach your bot's website. See [Open it from other devices](/running/network).

Set its point type to your giveaway tickets, and regular viewers collect free entries.

## Raid rewards

Pays your viewers for coming along when you raid someone. They post a message you choose in the other channel's chat.

1. Open **Raid Rewards** and turn it on.
2. Choose the point type and how many points.
3. Write the **message viewers must send**, such as `Penguin raid!`.
4. Click **Save**.

| Setting | What it does |
|---|---|
| Time Window (minutes) | How long after the raid people can post it, from 1 to 120 |
| Message viewers must send | Their message has to contain this. Capitals don't matter |
| Subscriber-only message | Another message that works for your subs, such as one with your emotes |
| Announce raid reward message | Posts the instructions when you start the raid |
| Send reminders | Posts them again after 30 and 60 seconds, if the raid hasn't gone yet |
| Announcement template | Can use `{target}`, `{message}`, `{submessage}`, `{minutes}`, `{points}`, `{pointtype}` |

**Who gets paid:** viewers who were in your chat when the raid went out, once each per raid.

::: tip Start the raid from the bot
Use `!raid name`, or the **Raid** button in [Raid History](/features/community#raid-history). Viewers are still paid if you raid from Twitch, but the bot can't announce the message or add the raid to your history.
:::
