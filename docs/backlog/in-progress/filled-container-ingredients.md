# Filled containers as crafting ingredients

- Status: In progress
- Priority: Medium
- Category: Crafting

When a recipe consumes the vessel itself, treat a vessel holding liquid as absent from the
ingredient pool. For example, a flask of biochemical fluid must not count as a flask for a
syringe. The same flask can still supply the liquid ingredient.

## Design

`docs/design/game/crafting.md` describes the native ingredient and consumption rules.
Under `docs/design/mechanics/crafting.md` the crafter selects the materials, the game shows
missing ingredients and the host retires only the items actually consumed.

## Work

- [x] Filter candidates before counting, matching or reserving ingredients. Use the same rule
  for recipe availability, highlights, pinned counts, recursive crafting and actual consumption.
- [ ] Check a filled flask alone shows the native missing-material state without a late refusal.
  With a filled flask first and an empty one later, use only the empty one. Cover ingredients
  inside carried containers and verify the filled flask and its contents on both clients.
- [ ] Recheck after filling or emptying a vessel. Preserve recipes that use the liquid itself,
  nonconsuming tools and the existing handling of batteries and stored items.

## Evidence

`retail-audit-20261216-pair-ac` ran `e56833e1b` on retail `27388784` over IP. The member's
filled canteen took the solid line. Both native ingredient views showed the wrong missing
ingredient. Adding an empty canteen in a carried bag still failed while reversing the order
worked. The fixture checks the native detail text, pin counts, filter and selected instances.
