# Deterministic enemy decisions

- Status: Todo
- Priority: Medium
- Category: Architecture

## Design

`docs/design/mechanics/enemy-combat.md` separates host selection from the victim's contact judgment.

Build `27388784` checks the collision gate before applying contact effects (`SpiderHandler.cs:244-248`).
An unconditional postfix can report a skipped hit. `Update` subtracts delta time before the timer test
(`:65-104`), so checking only the previous value misses a positive-to-expired crossing. Preserve the
game's retreat choice, including its random roll and the low-health branch.

Move host target selection, bite eligibility and item contact fallback into pure kernel decisions.
The adapter supplies native observations and applies effects. Each affected player retains the
[local hit judgment](../done/enemy-hit-determination-local.md).

Check ties, input ordering, missing players and native range boundaries. A hit already handled by
the game must produce no second effect. Replay the same facts independent of Unity and transport.
