# Filled containers as crafting ingredients

- Status: Done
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
- [x] Check a filled flask alone shows the native missing-material state without a late refusal.
  With a filled flask first and an empty one later, use only the empty one. Cover ingredients
  inside carried containers and verify the filled flask and its contents on both clients.
- [x] Recheck after filling or emptying a vessel. Preserve recipes that use the liquid itself,
  nonconsuming tools and the existing handling of batteries and stored items.

## Evidence

`retail-audit-20261216-pair-ac` ran `e56833e1b` on retail `27388784` over IP. The member's
filled canteen took the solid line. Both native ingredient views showed the wrong missing
ingredient. Adding an empty canteen in a carried bag still failed while reversing the order
worked. The fixture checks the native detail text, pin counts, filter and selected instances.

`retail-audit-20261216-pair-ad` on `b80b2b592` passed all three IP cases on the same game build.
`crafting-vessel` took 30.1 s. Both clients saw the nested empty canteen go from contained to
terminal, the same carried vessel go from 30 to 20 mL and one carried syringe. The owner also
checked both candidate orders, emptying, refilling and retained tool use. `craft-panel` opened 89
rows and closed with the native key in 5.6 s. `crafting-outcome` passed in 4.9 s. Host/member
warnings were 4/1, 1/0 and 2/0 with zero errors. Resolver tests cover single-vessel amounts,
alternate branches, retained tools, battery protection and condition sums.
