# Deterministic enemy decisions

- Status: Todo
- Priority: Medium
- Category: Architecture

## Design

`docs/design/mechanics/enemy-combat.md` separates host selection from the victim's contact judgment.

Move host target selection, bite eligibility and item contact fallback into pure kernel decisions.
The adapter supplies native observations and applies effects. Each affected player retains the
[local hit judgment](../done/enemy-hit-determination-local.md).

Check ties, input ordering, missing players and native range boundaries. A hit already handled by
the game must produce no second effect. Replay the same facts independent of Unity and transport.
