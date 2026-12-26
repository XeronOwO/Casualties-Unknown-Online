# Spawning world entities

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Issue 7

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`.

## Expected outcome

An authorized player should be able to discover and spawn world entities, including traps, through both `spawn` and `summon`. Keep items available and distinguish the two kinds of targets in syntax and completion.

## Observations on `97b841330`

The host attempted to create a spike through the item path and refused creation. Entity support needs independent discovery and native placement rules.

## Run sheet

- [ ] Inventory supported entity families and their normal creation rules. Include help, suggestions, permissions and invalid IDs.
- [ ] Check host and member creation, actual behavior, replication and late arrival. Preserve the normal item path.
