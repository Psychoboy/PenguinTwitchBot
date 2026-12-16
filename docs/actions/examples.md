# Examples

Complete actions you can copy. For each one, make the command under **Commands → Action Commands**, then a new action under **Actions → Manage Actions** with a **Chat Command** trigger and the steps listed.

Many of these are also [recipes](/actions/#make-an-action), which do it all in one form.

## Hug

`!hug ninja` replies "Alex gives ninja a big hug!"

| Step | Settings |
|---|---|
| Send Message | `%user% gives %targetorself% a big hug!` |

`%targetorself%` means someone who types only `!hug` hugs themselves.

## Random answers

`!8ball` gives a different answer each time.

1. Turn on **Random Action** in the action's settings.
2. Add a **Reply to Message** step for each answer: `Yes.`, `No.`, `Ask again later.`

The bot uses every answer once before repeating any.

## Roll a number

`!love ninja` replies "Alex and ninja are 73% compatible."

| Step | Settings |
|---|---|
| Send Message | `%user% and %target% are %random(0, 100)%% compatible.` |

The extra `%` at the end is the percent sign.

## Check what they typed

`!hug` with no name explains itself instead of sending a broken message.

| Step | Settings |
|---|---|
| Logic: If/Else | First value `x%target%`, operator `Equals`, second value `x` |
| ↳ If True: Reply to Message | `Tell me who to hug: !hug name` |
| ↳ If True: Break | |
| Send Message | `%user% gives %target% a big hug!` |

An If/Else needs something in both boxes. With the extra `x`, an empty `%target%` leaves just `x`.

## Charge points for a command

`!airhorn` costs 100 points.

**The simple way:** edit the command, set **Point Cost** to `100` and choose the **Point Type**. See [Point cost](/actions/commands#point-cost).

**With steps:** use these instead if you want your own message, or a price that changes. Leave **Point Cost** at 0, or people pay twice.

**SubActions:**

| Step | Settings |
|---|---|
| Manage Points | Operation `Remove`, Target User `%User%`, Amount `100` |
| Play Sound | Your sound |

**Catch SubActions:**

| Step | Settings |
|---|---|
| Reply to Message | `You need 100 points for that.` |
| Reset Cooldowns | Leave as it is, so they can try again |

If the viewer doesn't have enough, nothing is taken, the sound doesn't play and the Catch steps run. Keep **Manage Points** first, or people get the sound for free.

## A prize with a chance

`!lucky` gives 500 points one time in ten.

| Step | Settings |
|---|---|
| Random Number | Minimum `1`, maximum `10` |
| Logic: If/Else | `%random_int%` `Equals` `1` |
| ↳ If True: Manage Points | Operation `Add`, Amount `500` |
| ↳ If True: Send Message | `%user% wins 500 points!` |
| ↳ If False: Send Message | `Not this time, %user%.` |

## Raid welcome by size

Two actions, each with a **Channel Raid** trigger.

| Action | Trigger limit | Steps |
|---|---|---|
| Small raid | Maximum 19 viewers | Send Message: `Welcome, raiders from %user%!` |
| Big raid | Minimum 20 viewers | Alert with a video, Fireworks with `$math(min(%viewers%, 50))$` bursts, and Execute Default Command: `so` with `%name%` |

## Swap a scene for ten seconds

A channel point reward shows a silly camera, then goes back. You need an [OBS connection](/guides/alerts#let-the-bot-control-obs).

1. Make a [blocking queue](/actions/queues-and-history#stop-actions-from-overlapping) and use it for this action, so two redeems don't fight.
2. Add a **Channel Point Redemption** trigger for the reward.

| Step | Settings |
|---|---|
| OBS - Set Scene | `Silly cam` |
| Delay | `10000` |
| OBS - Set Scene | `Main` |

## Moderator-only extras

`!game` shows the current challenge. Moderators can change it by typing after the command.

| Step | Settings |
|---|---|
| Logic: If/Else | `%ismodorhigher%` `Equals` `True` |
| ↳ If True: Logic: If/Else | `x%args%` `NotEquals` `x` |
| ↳↳ If True: Set Global Variable | Name `challenge`, value `%args%` |
| Get Global Variable | Global name `challenge`, local name `challenge` |
| Send Message | `Today's challenge: %challenge%` |

## Reset things when you go live

One action with a **Stream Online** trigger:

| Step | Settings |
|---|---|
| Counter | `wins`, operation `Reset` |
| Set Global Variable | `challenge` set to `None yet` |
| Toggle Timer Group Enabled | Your reminders, on |

Nobody typed a command, so the counter's ranks don't apply here.

## Ask an AI

`!ask` answers a question. You need an OpenAI key.

| Step | Settings |
|---|---|
| OpenAI Prompt | Prompt `%args%`, instructions `You are a friendly Twitch bot. Answer in under 300 characters.` |
| Reply to Message | `%AiResponse%` |

Set a cooldown, since every question costs you a little.
