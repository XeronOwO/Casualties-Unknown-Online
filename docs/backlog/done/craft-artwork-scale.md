# Casualties Craft artwork

- Status: Done
- Priority: Medium
- Playtest 2027-01-01 · Cases 9, 35

## Design

With several effects active, players should be able to identify each symbol
without it touching the frame or obscuring a neighbor. Removing an effect
should leave the next icon in its usual place.

On the ground beside native gear, a bow should look usable by the character
who picks it up. Both players should see the same proportions as it moves
from the floor to the hand and back. An arrow should keep its size through
release, flight and landing. Check the rest of the item catalog against the
same art scale. Preserve inventory layout, grip, loose-item collision and
combat behavior. Placed structures use the footprint of their visible sprite.

See [`docs/design/surfaces/remote-body-presentation.md`](../../design/surfaces/remote-body-presentation.md).

## Run sheet

- [x] **9** — Inspect every add-on status icon, including blue blood, against the native frame. Preserve proportions and keep pixels inside the border.

- [x] **35** — Compare world sprites against authored sizes and native scale for all add-on items, including the bow and arrows. Check dropped, held and flying forms on both clients. Inspect shared asset conversion before adjusting individual art.

## Verification

Both isolated IP clients reproduced the two scale errors before the fix.
The port used 16 pixels per world unit for art authored at 8. A native
bandage used 8. In the opposite direction, the HUD sized a 20-pixel icon
at 125 canvas units inside a 60-unit frame. Native icons used about 33.3
pixels per unit. Keep the API default and apply the artwork's density to
the Craft catalog. Constrain custom HUD images to their own frames once
on creation. Keep smaller images, native icons and tooltip targets intact.

On 2027-01-02 both clients verified 68 files in the Release acceptance
build based on `51fe9e573`. SHA-256 prefixes matched for GameAdapter
`B0339C4EC99A`, CasualtiesCraft `9B5299100600` and Acceptance
`B78BD5BB6ADC`. The `crafting` case passed. Use `craft-artwork` on each side.

- **9** — Set blue blood for both players to 3000, 3750, 4550 and 5500 ml.
  All four stages measured 60.06 units square in matching frames. The
  oxygen icon measured 60 in a 60-unit frame. Inspect the expanded row
  with the pointer near the bottom. Both symbols had clear borders next
  to native effects. Removing blue blood cleared both icons on both clients.
- **35** — Each client loaded 39 distinct Craft templates at 8 pixels per
  unit. Use `item-provide` for the guest's metal bow and plastic arrow,
  `aim-at-world` and `stage-bind` for a full draw, then observe the shot
  with `arrow-crossing` and `craft-archery`. Both measured the bow at
  4.5 × 5 units in hand, at full draw and after dropping it, up from
  2.25 × 2.5. The visible shaft stayed 3 units long across 59 host and
  15 guest samples. Both saw it stop at (48.5, 471.5). Using the table
  and charge packs produced one of each per client. `craft-structures`
  measured a selectable 7.375 × 4.25 table and a solid 2 × 2 charge.
  The full catalog check covers templates and asset declarations.
  The live handling and flight checks used representative equipment.

Seven focused regressions failed before the change. The fixed tree passed
369 focused tests, 1,010 repository checks and solution format verification.
