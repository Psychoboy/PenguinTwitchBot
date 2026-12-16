# Global Variables

A global variable keeps its value until you change it, even after a restart. Ordinary variables disappear when their action ends.

- Save one from an action with **Set Global Variable**.
- To use one, add **Get Global Variable** first. It copies the value into an ordinary variable you name.

> [!IMPORTANT]
> `%champion%` doesn't work just because there's a global variable called `champion`. Load it with **Get Global Variable** first.

Type names without `%`. For numbers that go up and down, use a [counter](/actions/counters).
