# Physics for spawned categories

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Issue 8

## Design

[Item custody](../../design/model/item-custody.md) in `docs/design/model/item-custody.md`.

## Expected outcome

Ordinary loose items from `spawncategory` hang in the air even though dolls settle. Match normal item physics across categories, with only genuine native exceptions.

## Playing through a drop

A player releases a category above a floor. Everyone nearby should see
the loose objects fall, bounce or roll as their individual counterparts
would, then come to rest. A player can pick one up and drop it again.
Rejoining or continuing a save should show the same objects where they
settled. Keep the behavior of intentionally locked objects at their sites.

## Run sheet

- [ ] Compare falling, collisions and rest for ordinary items and dolls against individual creation on both peers.
- [ ] Check pickup and subsequent release so replication cannot pin a settled or carried object.
