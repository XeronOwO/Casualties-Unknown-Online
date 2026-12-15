# Filled containers as crafting ingredients

- Status: Todo
- Priority: Medium
- Category: Crafting

When a recipe consumes the vessel itself, treat a vessel holding liquid as absent from the
ingredient pool. For example, a flask of biochemical fluid must not count as a flask for a
syringe. `CraftingContentsGuard.ShouldRefuse` currently checks the selected ingredients at
consumption time. Rejecting the whole craft then can also hide a usable empty flask.

## Design

`docs/design/game/crafting.md` describes the native ingredient and consumption rules.
Under `docs/design/mechanics/crafting.md` the crafter selects the materials, the game shows
missing ingredients and the host retires only the items actually consumed.

## Work

- [ ] Filter candidates before counting, matching or reserving ingredients. Use the same rule
  for recipe availability, highlights, pinned counts, recursive crafting and actual consumption.
- [ ] Check a filled flask alone shows the native missing-material state without a late refusal.
  With a filled flask first and an empty one later, use only the empty one. Cover ingredients
  inside carried containers and verify the filled flask and its contents on both clients.
- [ ] Recheck after filling or emptying a vessel. Preserve recipes that use the liquid itself,
  nonconsuming tools and the existing handling of batteries and stored items.
