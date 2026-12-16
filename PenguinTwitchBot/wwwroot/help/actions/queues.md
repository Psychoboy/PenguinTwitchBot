# Action Queues

A queue decides whether actions can run at the same time.

- **Default** runs many at once. You can't change or delete it.
- A **Blocking Queue** runs one at a time. Use one for alerts or sounds that shouldn't overlap, and choose it in each action's **Queue Name**.

An action is running until its last sub-action ends. Add a **Delay** as long as the sound or video, or the next one starts too early.

**Clear Queue** throws away everything that's waiting.

> [!WARNING]
> Pausing a queue doesn't save actions for later. New ones are dropped, and so are the ones that were waiting.
