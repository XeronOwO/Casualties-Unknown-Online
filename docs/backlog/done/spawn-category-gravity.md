# Physics for spawned categories

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Issue 8

## Design

[Item custody](../../design/model/item-custody.md) in `docs/design/model/item-custody.md`.

## Expected outcome

Give every item from `spawncategory` its ordinary physics as soon as it appears. Keep any behavior specific to the prefab.

## Playing through a drop

A player releases a category above a floor. Everyone nearby should see
the loose objects fall, bounce or roll as their individual counterparts
would, then come to rest. A player can pick one up and drop it again.
Rejoining or continuing a save should show the same objects where they
settled. Keep the behavior of intentionally locked objects at their sites.

## Cause and change

Native `ConsoleScript` explicitly sets gravity to zero for category drops
but leaves individual items and the `plushies` row alone. The adapter also
wrote an artificial rigidbody component to each item's state and restored
that override after transfers. Keep the scatter within three units of the
requested position and use the ordinary loose item path for each definition.
Remove the category override at creation, capture and restore. Leave native
prefab values, pickup effects and intentional site locks alone.

Native `Body.PickUpItem` disables simulation. `DropItem` restores it and
`ThrowItem` adds velocity and spin after calling `DropItem`. None of these
operations resets the gravity scale. A category drill that starts with a
zero scale can float again after either release. This differs from
`FreshItemDrop`, which restores gravity when its temporary effect ends.
The fix must apply at creation, even when nobody picks up the item.

## Run sheet

- [x] Compare falling, collisions and rest for ordinary items and plushies against individual creation on both peers.
- [x] Check hand pickup, dropping and throwing a drill so replication cannot pin a settled or carried object.

## Verification on 2026-12-26 UTC

Passed `world-commands` on an owned direct IP pair. The case took 96.8 s
after 28.2 s of shared setup. Both clients ran
`0.1.0+86fbeb377d2d96b12b32261c51c313a63c977b92-dirty` with 372 verified
patches. The deployed adapter and runtime SHA-256 prefixes were
`1B33D2482770` and `EE031738C245` respectively.

- In a fresh world, make a clear lane with a wooden floor at y = 471 and
  sides to catch rolling items. Two earlier tests used an open platform
  and a lane with existing terrain. A plushie escaped the first and a
  control settled above the second. Both were unsuitable for comparing
  heights. The production build stayed the same.
- The guest spawned the trash pool. The host saw a circuit board at
  y = 477.64 and scrap metal at 473.54. Both fell. The host summoned
  another board and a plushie separately above the same surface. All
  four objects settled on both peers at y = 471.37 to 471.83 with
  gravity scale 1. The guest picked up the first board and dropped it.
  Both clients observed its return at y = 471.51 to 471.52. Check the
  same four IDs on rejoin and after Save and Continue. The restored
  heights were 471.43 to 471.83 on both peers, with speeds below 0.02
  units per second and gravity scale 1 throughout.
- The `drill-gravity` recipe calls the game's native category delegate and
  the online command in the host process. Each gets the same temporary
  pool of two real tool definitions. Take each new item in hand. Drop the
  mini laser drill and throw the heavy drill at half force. The native
  scale at creation, in hand and on release was 0 for both tools. All
  six online readings were 1. Both throws exceeded 11 units per second.
  The drill comparison reads the actual rigidbodies in one frame on the
  host. The separate loose item sequence above exercises both peers.
- Seven host and six guest warnings occurred during the case, with zero
  in-case errors. They covered sample content, rejoin, stale traffic and
  inventory reconciliation. A guest inventory snapshot reported the
  native mini drill leaving the hand before the drop event caught up.
  This was during the direct native control, before the online sample.

The solution built cleanly. All 298 focused tests and 91 targeted gate
checks passed, followed by all 948 normative checks. The category test
first failed because a dedicated placement
path bypassed ordinary item creation. It now checks the requesting member's
position, two separate item records on each peer and no state override.
Scoped formatting passed with a workspace load warning.

## Landing area on 2026-12-31

The [driver comparison](1.0-acceptance-under-five-minutes.md#connection-lifetime-and-failure-handling)
exposed a fixture assumption. The newly summoned plushie stopped 2.28
units above the floor. The other three tracked items landed normally.
That run did not record the supporting collider. Requiring a naturally
empty chamber also failed on a map with terrain at all 23 candidate heights.

Repeat `world-commands` on an owned fresh pair. The host now finds room
away from non-tile colliders before editing the terrain. Both peers check
the actual space inside the walls before spawning. The height, speed,
gravity and identity checks are unchanged. The passing run encountered
a circular ground collider and moved the floor from 473 to 481. After
pickup, release, rejoin and Continue, the guest threw the same board.
The host observed 99 continuous physics steps, contact at x = -0.003
against the wall at zero and no crossing. Final positions differed by
0.019 horizontally and 0.113 vertically, within the 0.25 tolerance.
