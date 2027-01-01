# Casualties Craft commands

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 10, 11

## Design

Expose readable command names and consistent player arguments.

See [`docs/design/mechanics/console.md`](../../design/mechanics/console.md).

## Run sheet

- [ ] Remove the redundant casualties_craft_ command prefix across the add-on, its usage lines and examples. Keep content IDs namespaced. Check registration for collisions.

- [ ] Audit blueblood operations. A player argument currently appears as a position, suggests a player literal and accepts @s without offering selectors. Align parsing, help and completions. Support @a where multiple players are meaningful and check each outcome.

The command audit found that the shared target helper rejects every
multi-player selection. Cover supplies, surgery preparation and unlocks,
level changes and all blood operations, including per-player queries.
Keep a spatial destination only for operations that work at a point.
