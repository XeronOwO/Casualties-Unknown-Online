# Noclip

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 36, 37, 40

## Design

Prevent unintended falls, targeting and interactions while passing through terrain.

See [`docs/design/mechanics/world-interaction.md`](../../design/mechanics/world-interaction.md).

## Run sheet

- [ ] **36** — After repeated knockouts and recovery, releasing upward movement can cause a fall. Verify stable flight and correct release on exit.

- [ ] **37** — Audit targeting, hits, entanglement and forced movement, including sonic gun damage, grab grass, falls and fractures, cargo embedding, ragdoll drops and snapback, and ceiling turrets. Cover native behaviour as well as multiplayer paths. Ensure normal hazards resume on exit.

- [ ] **40** — Mine from inside a block without descending. Check for a stale falling wind loop after sustained mining. Toggling noclip again currently clears it. Verify both the sound and physical state without toggling.
