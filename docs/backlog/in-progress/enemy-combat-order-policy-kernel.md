# Deterministic enemy decisions

- Status: In progress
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

## Acceptance

- Select the same player under permutations, with the native local result winning ties. Exclude
  absent bodies for crystal targeting and non-finite readings for all targets.
- Compare the game assembly's query and both uses of its result. A positive timer crossing zero
  must reach the in-world target, and the native retreat must still turn away at low health.
- Keep the original contact gates, sounds, bounce, stun and health write. Only the distance test
  admits remote players. Relay an actual item health loss once and leave fall damage alone.
- Verify native enemy pairing and removal on both clients. Distinguish those readings from AI tests.
- A chase with clear sight produces positional sound. Each observer checks local range and sight
  before changing the music. This notification cannot damage a player or substitute for a bite.
