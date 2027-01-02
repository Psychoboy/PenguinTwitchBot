# Viewers and moderation

Everything under **Viewers** in the menu: who your viewers are, quotes, raids and banned words.

## Viewers

Open **Viewers → Viewers** and type at least 3 letters of a name. Names a viewer used before work too. Click **View Profile** to see:

- Messages, watch time and points, with their rank
- When they followed, subscribed and were last seen
- **Name History:** their earlier usernames and display names, and when the bot noticed each change
- **Chat History:** their recent messages, with or without commands, including ones sent under an earlier username
- **IP & Security:** the addresses they used your website from, and who else used them

The bot records name changes from this version on. It can't look up names someone used before that.

**Custom Title** gives someone a nickname that the bot can use. **Sign Out Everywhere** ends their sessions on your website.

**Moderators, VIPs & Subscribers** lists everyone with a role without searching, most recently seen first. Roles come from Twitch every hour (the **Update Roles** job under [Scheduled Jobs](/features/settings#scheduled-jobs)). Click **Update Roles** on the list to get them right away; people fish update too. Filter by role, or by **Not seen in** 30 days up to a year, to find VIPs who haven't been around for a while. **Remove VIP** takes their VIP away on Twitch after you confirm. Only the streamer and editors see it.

The bot has no ban button. Time out and ban people on Twitch, or use [banned words](#banned-words) to do it automatically.

Someone you ban permanently on Twitch is left out of the leaderboards, and the quotes they added are hidden. This ends when you unban them. Changing their name doesn't get them back on the leaderboards, but quotes saved under the old name can show again. Timeouts don't count.

### Second accounts

**Shared IP Accounts**, at the bottom of the page, lists accounts that used your bot's website from the same address. Use it when someone might be entering a giveaway twice.

It isn't proof. Family members, roommates and people on the same mobile network can share an address. The bot only sees this for people who signed in to your website, not for people who only chat.

IP addresses are personal data, and only the streamer and moderators can see them. They're deleted after 6 months unless you choose another time under [Data Retention](/features/settings#data-retention).

## Subscribers

**Viewers → Subscribers** lists current and past subscribers, with their months and streak. The list updates by itself, and **Sync from Twitch** checks everyone again. Twitch doesn't always say how many months someone has, so you can correct the total and the streak with the edit button.

**Current** and **Past** choose who is listed. Someone whose subscription ended stays under **Past**, with their months, until they subscribe again. Gifted subscriptions show who gave them.

## Followers

**Viewers → Follower Sync** keeps a list of your followers. With it, someone who unfollows and follows again doesn't trigger your follow alert twice.

- **Sync New Followers** adds new ones.
- **Full Resync** also removes people who unfollowed, so they can trigger the alert again.

**Scheduled Follower Sync** runs either one every week, two weeks, month or three months. It's off at first.

**Check persisted followers first** makes follower-only commands, giveaways and follow age use this list before asking Twitch. That's faster, but someone who unfollowed still counts as a follower until the next full resync. Turn it off to always ask Twitch.

## Connected viewers

**Viewers → Connected Viewers** shows who has your bot's website or Twitch extension open now, and on which page. Use the button next to someone to sign them out.

## Known bots

Add other bots, such as Nightbot or StreamElements, under **Viewers → Known Bots**. They then:

- don't earn points, watch time or message counts
- can't be picked by [Select Random Viewers](/actions/sub-actions#select-random-viewers) or [For Each Viewer](/actions/sub-actions#for-each-viewer) steps
- can't enter the [viewer wheel](/features/wheel#draw-a-viewer) or the [UFO claw](/features/ufo-claw#draw-a-viewer)
- can be left out of your [credits](/features/credits)

Your bot's own account always counts as a known bot.

## Quotes

| Command | Who | What it does |
|---|---|---|
| `!quote` | Everyone | Shows a random quote |
| `!quote 12` | Everyone | Shows number 12 |
| `!quote word` | Everyone | Finds a quote by its text, game or who added it |
| `!addquote text` | Moderators | Adds one, with the game you're playing |
| `!delquote 12` | Moderators | Deletes number 12 |

Under **Viewers → Manage Quotes** you can:

- **Add Quote** without using chat, and say who added it
- correct the text or the game, or delete one
- search by text, game, who added it or number, or show one game only

Viewers can read them all on your bot's website. **View Public Page** opens that list.

Quotes need the **QuoteSystem** feature under **Settings → Bot Settings → Feature Services**.

## Raid history

**Viewers → Raid History** lists everyone who raided you or was raided by you, with how often, how many viewers, and whether they're live now.

To find someone to raid at the end of your stream:

1. Click **Online only**. The bot checks who's live about every 10 minutes.
2. Use **Not raided back** for people you owe a raid, or **Stream team** for teammates.
3. Click **Raid** next to one and confirm.

`!raid name` does the same from chat. Starting it either way also posts your [raid reward](/features/bonuses) message.

- **Show live team members** adds people from your Twitch teams who are live, even if you never raided each other.
- The button next to a creator adds an [automatic shoutout](/features/shoutouts#automatic-shoutouts).
- **Clean Up** removes people with no raid either way for 30 days up to a year.

## Banned words

**Viewers → Blacklist** times out or bans people for what they write. Twitch has its own AutoMod and blocked terms, which stop a message before anyone sees it. Use this for an automatic timeout or a reply.

1. Click **Add Filter** and type a word or phrase.
2. Choose how long the timeout is, or **Permanent ban**.
3. Type a reason for Twitch's moderation log, and a chat message, or choose **Silent**.
4. Type an example under **Try it** to see whether it's caught. Save.

::: warning It matches parts of words
`ass` also catches "class" and "grass". For whole words only, turn on **Use regular expression** and write `\bass\b`.
:::

Regular expressions can also catch different spellings, such as `d[i1]sc[o0]rd`. Capitals only don't matter for normal phrases. Start a regular expression with `(?i)` if they shouldn't matter there either.

**Test All Rules** checks a message against every filter.

Moderators and the streamer are never filtered. Everyone else is, including regulars, subscribers and VIPs.
