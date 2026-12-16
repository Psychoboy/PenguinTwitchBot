# Channel point rewards

Make something happen when a viewer redeems a reward with Twitch's channel points. Your channel needs to be an Affiliate or Partner.

1. Open **Actions → Manage Actions → Create from Recipe → Channel point redeem**.
2. Choose **Create new reward** and enter its name and cost, or pick an existing one. Turn on **Require viewer input** if they should type something.
3. Write the chat message. `%user%` is who redeemed it, and `%UserInput%` is what they typed.
4. Add an overlay alert, a sound or fireworks if you like.
5. Create it, and redeem it yourself to try it.

## Read messages aloud

Use the **TTS reader** recipe with a reward that asks for text. Pick the voices under **Configuration → Settings → Voices**. Several run on your own computer and need no account.

::: tip
Anything a viewer types gets read out. Make the reward expensive enough that people think first, and leave **Skip Queue** off if you'd like redemptions to wait in your Twitch queue, where you can refund them.
:::

## Manage your rewards

**Configuration → Points & Rewards → Channel Points** lists every reward on your channel. Click **Create Reward** to add one.

| Setting | What it does |
|---|---|
| Name | Up to 45 characters |
| Cost | Twitch channel points, not the bot's points |
| Prompt | Shown when redeeming. Up to 200 characters |
| Require viewer input | They have to type something |
| Skip the request queue | Twitch marks it as done straight away. Otherwise it waits in your Twitch queue, where you can complete or refund it |
| Limit per stream | How many times it can be redeemed |
| Limit per viewer per stream | The same for one viewer |
| Cooldown between redemptions | How long everyone waits |
| Background Color | Its color in chat |

**Pause** keeps a reward visible but stops redemptions. Turning it **off** hides it.

::: warning Rewards made on Twitch
Twitch only lets an app change rewards that the same app created. Others are marked **External**, and you can only look at them here. They can still trigger actions. To let the bot pause or change one, make it again in the bot.
:::

The bot never completes or refunds redemptions. Do that in your Twitch queue.

## Change rewards from an action

These steps work on rewards made in the bot:

- **Set Channel Point Enabled State** shows or hides a reward. For example, show a bonus reward when a counter reaches its goal.
- **Set Channel Point Paused State** pauses or resumes it. For example, pause jump scares during a break.

See [Points and channel points](/actions/sub-actions#points-and-channel-points) for the steps and [Twitch events](/actions/triggers#twitch-events) for the trigger and its variables.

## Ideas

- **Pause** a reward during a boss fight: add a step that pauses it to a Stream Deck [action](/guides/stream-deck).
- **Swap to a silly scene** for ten seconds with the OBS steps.
- **Give the bot's own points** for channel points with a **Manage Points** step.
