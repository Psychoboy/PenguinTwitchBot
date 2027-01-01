# Stream credits

Rolling credits for the end of your stream, filled in with that stream's followers, subs, raiders, chatters and more. The bot collects the names while you're live.

## Set it up

1. Open **Overlays & OBS → Stream Credits**. The preview on the right shows how it looks with made-up names.
2. Choose a theme and check the sections. Click **Save Profile**.
3. Add it to OBS in one of two ways:
   - Click **Copy OBS URL** and add it as a **Browser** source, `1920` × `1080`
   - Add the **Credits** widget to a layout in the [Overlay Editor](/features/overlay-editor)
4. Click **Test Roll (Fake)** to see it in OBS.

At the end of your stream, click **Roll Live**.

## Roll them automatically

- **From an action:** use the [Credits - Play / Roll](/actions/sub-actions#stream-credits) step, started by a command or a Stream Deck key. Put an OBS step before it to switch to your credits scene.
- **When the scene opens:** set **Start Behavior** to **Auto-Start on Load**, and turn on **Refresh browser when scene becomes active** for the source in OBS.

When the credits finish, the [Credits Completed](/actions/triggers#everything-else) trigger can run an action, for example to raid someone or switch scene.

## Choose what's in them

Credits are made of sections, such as "Subscribers" or "Raids". Drag them into order, and use the buttons to edit, copy or delete one. **Quick Grouping Presets** fill in the common ones.

Each section can combine several sources:

| Group | Sources |
|---|---|
| Support | New subs, resubs, sub gifters, people who got a gift, sub upgrades, cheers, bits power-ups, bits badges, charity donations, top supporters |
| Community | New followers, raids, watch streaks, chatters, moderators, VIPs |
| Fun | Channel point redemptions, giveaway winners, top anglers, overlay game winners, song requesters |
| Leaders | Best players in each overlay game, new game records, game night standings, wheel and UFO claw winners, fishing season leaders, fishing goals, fishing streaks, channel goal contributors |
| Your own | A fixed cast list, and names added by an action |

| Setting | What it does |
|---|---|
| Hide automatically when empty | No raids, no Raids section |
| Entry Format Template | What each line says: `{name}`, `{amount}`, `{detail}`, `{tier}` |
| User Aggregation | One line for each person with everything added up, or one line for each event |
| Sort Order | Highest amount, newest, oldest, A to Z or random |
| Minimum Amount | Leaves out smaller ones, such as cheers below 100 bits |
| Max Entries | The most names to show. `0` shows all |
| Layout Override | One to four columns, pills, cards or a classic cast list |

For a list of the best players, use the **Game Leaders** preset. It shows one leader for each game from this stream. In the section you can choose the games, or show the top players of each. Keep **Sort Order** on **Most Recent First** and `{detail}` in the template, so games stay together and time trials show their times.

Fishing season leaders and streaks always show the season so far, whatever stream the credits cover.

Use **Static Cast Entries** for people who are always in the credits, such as your artist.

## Choose which stream they cover

| Time Window Mode | What it covers |
|---|---|
| Since Stream Start | This stream, plus 15 minutes before it. Normally what you want |
| Last Completed Stream | The stream before |
| Rolling Lookback | The last hours or days you choose |
| Since Manual Checkpoint | Everything since you clicked **Mark Checkpoint Now**. Good for a subathon over several days |
| Specific Stream Session | One stream from the list |
| Custom Date Range | Between two dates |

## Change how they look

There are seven built-in themes, from classic cinema to a space crawl. **Clone to Customize** makes a copy you can change: colors, fonts, background, avatars and animation.

Under the profile's **Playback**, set the speed, or the total time you'd like it to take. You can also add music with its address, volume and looping.

If you know CSS, both the theme and the profile have a box for it. Useful names are `.credits-section`, `.credits-section-title`, `.credits-entry` and `.credits-avatar`, and the variables `--credits-accent` and `--credits-text`.

**Export** and **Import** share a theme or profile as JSON.

## Leave people out or add them

- **User Exclusions** leaves out known bots, you, the bot account and any names you list.
- **Events & Sessions** lists everything collected. Delete a line, or add one with **Add Manual Entry**.
- The [Credits - Add Manual Entry](/actions/sub-actions#stream-credits) step lets an action add someone, such as a `!creditme` command.

Events are deleted after the **Event Retention** time on the same tab.

## Test with real names

**Test Roll (DB Viewers)** uses real viewers from your bot, so you can check long names and pictures. Neither test changes what was collected.

## Make more than one

Make a **profile** for each occasion, such as your normal outro and a subathon. Each has its own sections, time window and theme, and its own OBS address.
