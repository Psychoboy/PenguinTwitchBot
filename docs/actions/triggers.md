# Triggers

A trigger decides when an [action](/actions/) runs. In **Actions → Manage Actions**, open an action and click **Add Trigger**.

An action can have several triggers, and runs when **any** of them fires. One trigger, such as a command, can start several actions.

Each trigger gives the action variables, such as who followed or how many viewers raided. They're in the tables here, and in the **Available Variables** button in the editor.

## Chat

| Trigger | Runs when | Set it up in |
|---|---|---|
| Chat Command | Someone types the command | The trigger (**Create New**) or **Commands → Action Commands** |
| Chat Keyword | A message contains a word or pattern | The trigger (**Create New**) or **Commands → Keywords** |
| Emote Combo | Chat starts an emote combo, and at each combo level | **Overlays & OBS → Emote Effects → Combos**. Gives `%Emote%`, `%EmoteUrl%`, `%ComboCount%` |
| Shoutout | The bot shouts someone out, from `!so`, `!shoutout` or an [automatic shoutout](/features/shoutouts#do-more-on-a-shoutout) | Gives `%ShoutoutUser%`, `%ShoutoutDisplayName%`, `%ShoutoutUserId%`, `%ShoutoutGame%`, `%ShoutoutAvatarUrl%`, `%ShoutoutSource%` |

Chat Command and Chat Keyword give you the [command variables](/actions/variables#from-a-command-or-keyword). Ranks and cooldowns belong to the command, not the trigger: see [Commands and keywords](/actions/commands).

## Twitch events

| Trigger | Runs when | Limit it by | Gives you, besides the viewer |
|---|---|---|---|
| Channel Follow | Someone follows | | `%FollowDate%` |
| Channel Cheer | Someone cheers | Minimum and maximum bits | `%Amount%`, `%Message%`, `%IsAnonymous%` |
| Channel Subscribe | Someone subscribes for the first time | Tier, exclude gifted subs | `%Tier%`, `%IsGift%` |
| Subscription Renewal | Someone shares their resub in chat | Tier | `%Count%` (months), `%Streak%`, `%Tier%`, `%Message%` |
| Subscription Gift | Someone gifts subs | Minimum and maximum gifts | `%GiftAmount%`, `%TotalGifted%` |
| Subscription End | A subscription runs out | | |
| Channel Raid | Another streamer raids you | Minimum and maximum viewers | `%Viewers%` |
| Channel Point Redemption | Someone redeems a reward | Reward names | `%RewardTitle%`, `%UserInput%` |
| Bits Use | Someone uses bits on a cheer or power-up | Amount, type, power-up | `%Bits%`, `%Type%`, `%IsPowerUp%`, `%PowerUpType%`, `%CustomPowerUpTitle%` |
| Custom Power-up Redemption | Someone redeems one of your custom Power-ups | Price in bits, Power-ups | `%CustomPowerUpTitle%`, `%UserInput%`, `%Bits%`, `%CustomPowerUpPrompt%`, `%RedemptionId%` |
| Channel Ban | Someone is banned or timed out | | `%BanEndsAt%` |
| Channel Unban | Someone is unbanned | | |
| Ad Break Begin | Ads start | Automatic or started by you, length | `%DurationSeconds%`, `%IsAutomatic%` |
| Poll Started | A poll starts | | `%Title%`, `%Option1%`, `%DurationSeconds%` |
| Poll Ending Soon | A poll is about to close | Seconds left | `%SecondsRemaining%`, `%Leader%` |
| Poll Lead Changed | Another choice takes the lead | | `%Leader%`, `%PreviousLeader%` |
| Poll Ended | A poll ends | Ran to the end or ended early | `%Winner%`, `%WinnerPercent%`, `%IsTie%` |
| Prediction Started | A prediction starts | | `%Title%`, `%Option1%`, `%DurationSeconds%` |
| Prediction Ending Soon | A prediction is about to lock | Seconds left | `%SecondsRemaining%`, `%Leader%` |
| Prediction Lead Changed | Another outcome takes the lead | | `%Leader%`, `%PreviousLeader%` |
| Prediction Locked | No more predictions are taken | | `%Leader%`, `%TotalPoints%` |
| Prediction Ended | You choose the outcome or cancel | Winner chosen or cancelled | `%Winner%`, `%Status%`, `%TotalPoints%` |
| Stream Online | You go live | | `%StreamStartedAt%` |
| Stream Offline | You stop | | |
| Chat Notification | Twitch posts a notice in chat | Type of notice, and limits for each | [Many](#chat-notification) |

**The viewer** is `%user%` (display name), `%name%` (login) and `%userid%`.

### Good to know

- **Leave a limit empty for no limit.** For raids of 10 or more, set the minimum to 10 and leave the maximum empty.
- **Different replies for different sizes** need separate actions: one for raids up to 20, another from 21. Leave no overlap, or both run.
- **Tiers** are sent as Twitch sends them: `1000`, `2000` and `3000`, or `Prime` in some notices.
- **Gift bombs:** one person gifting 20 subs fires **Subscription Gift** once, with `%GiftAmount%` as 20. It also fires **Channel Subscribe** for each person who got one. Turn on **Exclude gifted subs** there, or you'll send 21 messages.
- **Anonymous** cheers and gifts have no viewer, so check the wording still makes sense.
- **Cheers and Bits Use overlap.** A cheer can fire both. Use one of them.
- **Custom Power-ups** fire both **Custom Power-up Redemption** and **Bits Use**. Use the first: it gives you what the viewer typed, and also runs when you redeem one yourself. Choose your Power-ups from the list, which comes from Twitch. They still match if you rename them. With none chosen, it runs for every one. Make the Power-ups on Twitch, since the bot can't create or refund them.
- **Channel points:** choose the reward in the trigger. With none chosen, it runs for every reward. See [Channel point rewards](/guides/channel-points).

### Polls and predictions

For example, to play a sound when a prediction locks, make an action with the **Prediction Locked** trigger and a [Play Sound](/actions/sub-actions) step.

- **Options** are `%Option1%`, `%Option2%` and so on, up to `%OptionCount%`. Add `Percent` for their share, and `Votes` (polls) or `Points` and `Users` (predictions) for the numbers, such as `%Option1Percent%`.
- **Totals** are `%TotalVotes%` for polls, and `%TotalPoints%` and `%TotalUsers%` for predictions.
- **Ties:** `%IsTie%` is `true`, and `%Winner%` or `%Leader%` has all tied names, such as `Golf & Racing`. When a prediction ends, `%Winner%` is always the one outcome you chose.
- **Ending soon** runs 30 seconds before the end unless you change it. It's skipped when the whole poll or prediction is shorter than that.
- **Lead changed** doesn't run for the first leader, and runs at most once every 5 seconds.
- **Cancelled predictions** have no `%Winner%`. Make one action for **Winner chosen** and another for **Cancelled**.
- They only run on channels that can use polls and predictions, which Twitch limits to Affiliates and Partners.

To show them on stream, add the [Poll and Prediction widgets](/features/overlay-editor#poll-and-prediction).

### Chat Notification

This covers notices that have no trigger of their own, such as watch streaks, announcements and charity donations. It also covers subs, gifts and raids, so don't use both for the same event.

::: warning
Choose at least one **Notice Type**. With none chosen, it never runs.
:::

Every notice gives you `%NoticeType%`, `%SystemMessage%` (Twitch's own wording), `%Message%` and `%IsAnonymous%`. The rest depend on the type:

| Notice | Variables |
|---|---|
| Sub | `%Sub.SubTier%`, `%Sub.DurationMonths%`, `%Sub.IsPrime%` |
| Resub | `%Resub.CumulativeMonths%`, `%Resub.StreakMonths%`, `%Resub.DurationMonths%`, `%Resub.SubTier%`, `%Resub.IsPrime%`, `%Resub.IsGift%`, `%Resub.GifterUserName%` |
| Gifted sub | `%SubGift.RecipientUserName%`, `%SubGift.SubTier%`, `%SubGift.DurationMonths%`, `%SubGift.CumulativeTotal%` |
| Community gift | `%CommunitySubGift.Total%`, `%CommunitySubGift.SubTier%`, `%CommunitySubGift.CumulativeTotal%` |
| Gift upgraded to paid | `%GiftPaidUpgrade.GifterUserName%`, `%GiftPaidUpgrade.GifterIsAnonymous%` |
| Prime upgraded to paid | `%PrimePaidUpgrade.SubTier%` |
| Pay it forward | `%PayItForward.GifterUserName%`, `%PayItForward.RecipientUserName%`, `%PayItForward.GifterIsAnonymous%` |
| Raid | `%Raid.UserName%`, `%Raid.ViewerCount%`, `%Raid.ProfileImageUrl%` |
| Announcement | `%Announcement.Color%` |
| Charity donation | `%CharityDonation.CharityName%`, `%CharityDonation.AmountValue%`, `%CharityDonation.AmountDecimalPlaces%`, `%CharityDonation.AmountCurrency%` |
| Bits badge | `%BitsBadgeTier.Tier%` |
| Watch streak | `%WatchStreak.StreakCount%`, `%WatchStreak.ChannelPointsAwarded%` |

Where there's a `…UserName`, there's also a `…UserLogin` and a `…UserId`.

Charity amounts have no decimal point. With 2 decimal places, `550` means 5.50.

## Timers and schedules

| Trigger | Runs when | Gives you |
|---|---|---|
| Timer Group | A [timer](/actions/timers) goes off | `%timer_name%`, `%timer_id%` |
| Stream Timer Reached Zero | A countdown on your overlay ends | `%timerName%` |

There's no viewer, so `%user%` is you.

## Games and fishing

Wins, losses, catches, round starts and tournament results. Under **Minigames**, pick the game first, then its trigger. See [Game and fishing triggers](/actions/game-triggers).

## Death counter

The built-in `!death` command has four triggers: **Added**, **Removed**, **Reset** and **Set**. They give you `%Game%`, `%NewCount%` and `%OldCount%`. Reset has no `%NewCount%`.

[Counters](/actions/counters) you make yourself run from their own command, so add steps to that action instead.

## Everything else

| Trigger | Runs when | Gives you |
|---|---|---|
| Banned Song Request | Someone requests a song you've banned | `%banned_song_title%`, `%banned_song_reason%`, `%banned_song_banned_by%`, `%banned_song_url%`, `%banned_song_id%`, `%banned_song_request%` |
| Stream Credits Completed | Your credits finish rolling | `%creditsProfile%`, `%totalEntries%`, `%totalSections%` |
| Manual | You click **Test**, or another action starts it | |

You don't need a Manual trigger to start an action from [another action](/actions/sub-actions#execute-action) or a [Stream Deck](/guides/stream-deck). Both work with no trigger at all.

## Turn a trigger off

Each trigger has its own switch, so you can stop an action answering raids without losing the setup. Deleting a trigger doesn't delete the command, keyword or timer behind it.

A **Feature Disabled** badge means the feature behind the trigger, such as fishing or a game, is turned off, so the trigger won't fire until you turn it back on.
