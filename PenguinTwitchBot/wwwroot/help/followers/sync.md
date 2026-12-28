# Follower Sync

Keeps a list of your followers, so someone who unfollows and follows again doesn't set off your follow alert twice.

- **Sync New Followers** adds new ones and keeps people who unfollowed.
- **Full Resync** also removes people who unfollowed, so they can set off the alert again.
- **Scheduled Follower Sync** runs either one for you. It's off at first.

**Check persisted followers first** makes follower checks use this list before asking Twitch. It's faster, but someone who unfollowed still counts as a follower until a full resync.
