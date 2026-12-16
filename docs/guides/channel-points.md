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

## Rewards the bot can change

Twitch only lets an app change rewards that the same app created. So the bot can edit, pause or disable rewards you made in the bot, but not those made on Twitch. Those can still trigger actions.

Manage them under **Configuration → Points & Rewards → Channel Points**.

## Ideas

- **Pause** a reward during a boss fight: add a step that pauses it to a Stream Deck [action](/guides/stream-deck).
- **Swap to a silly scene** for ten seconds with the OBS steps.
- **Give the bot's own points** for channel points with a **Manage Points** step.

**More:** [Rewards](/reference/features/channel-points/rewards) · [Reward triggers](/reference/features/channel-points/triggers-subactions) · [Voices](/reference/features/voices/engines)
