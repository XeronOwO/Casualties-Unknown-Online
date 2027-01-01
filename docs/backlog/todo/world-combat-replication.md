# World combat

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 28, 38, 44

## Design

Reconcile explosions, flying traps and damage to wrecks.

See [`docs/design/mechanics/world-interaction.md`](../../design/mechanics/world-interaction.md).

## Run sheet

- [ ] **28** — A host explosion command can remove terrain without guest sound or visuals. Test near and far listeners and verify damage at controlled distances. The reported absence of damage is unconfirmed.

- [ ] **38** — A flying rotating blade can damage blocks and make sound while invisible to a guest. Preserve flight and track spawn, visibility, movement and destruction on both clients.

- [ ] **44** — Attack a damaged pod with a plasma cutter as a guest. Reconcile sustained damage, displayed health and breakage with host state and check comparable damageable objects.
