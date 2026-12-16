# Timers

A timer runs an action again and again. Each time, it runs **one** of its actions, and uses them all before repeating any.

- **Minimum / Maximum Interval**: In seconds. The bot waits a random time between the two.
- **Minimum Messages**: How many chat messages there must be since the last run. The first run doesn't wait for them.
- **Repeat**: Off means it runs once, then turns itself off.
- **Online Only**: Runs only while you're live.

**Run Timer Group Now** runs it straight away, even if chat is quiet.

To turn a timer on or off from chat, add a **Toggle Timer Group Enabled** sub-action to an action.
