# Action Management

An **action** is something the bot does for you. **Triggers** decide when it runs, and **sub-actions** are the steps it takes.

### Make One

- **Create from Recipe** builds common actions from a form: replies, alerts, sounds, reminders, raffles, points and more. You can edit the result.
- **New Action** starts from nothing. Add a trigger, add sub-actions, then **Save** and **Test**.

### Settings

- **Group**: Keeps the list tidy.
- **Queue Name**: Use a blocking queue for actions that mustn't overlap.
- **Random Action**: Runs one sub-action instead of all of them. It uses each one once before repeating.
- **Concurrent**: Starts all sub-actions at once instead of in order.
- **Online Only**: Skips the action when you aren't live.

### When a Step Fails

The action stops. **Catch SubActions** run only for mistakes a viewer can make, such as not having enough points or naming someone who doesn't exist. They can use `%ActionErrorMessage%`. For anything else, look in **Actions > Action History**.

### Good to Know

- **Test** only has `%user%`. Other variables, such as `%args%`, show up as typed.
- **API URL**, in the action's menu, gives you the address for a Stream Deck or script.
- **Import** files only from people you trust.
