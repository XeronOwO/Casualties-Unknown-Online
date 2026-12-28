# Make location pings easier to spot without covering the target

- Status: In progress
- Priority: Medium
- Category: World overlays
- Related: [middle-click markers](../done/middle-click-location-marker.md), [world gestures](../done/direct-gestures.md)

## Player outcome

When someone marks a small pickup, a hazard or a spot on the ground, teammates
should notice the ping quickly and still recognize what is underneath it.
The current mark is small, looks out of place and partly covers the target.
Increasing the size of a solid mark over the same point would make that last
problem worse.

## Design

Use an original, larger pixel-art silhouette that fits the game's sprites.
Keep the precise point visible. An open center or an offset pointer could
work. Together's markers may inform the design without copying the artwork
or reproducing its layout. Preserve the familiar gestures and timing in
[docs/design/surfaces/world-overlays.md](../../design/surfaces/world-overlays.md).

## Run sheet

- [ ] Keep the selected point visible on top of a small object, a hazard and mixed terrain.
- [ ] Verify shape, contrast, clipping, quick repeats and their new location on both peers.
- [ ] Check pointer ownership, camera movement, screen edges, expiry and cost.

## Interaction

Use four short pixel corners with a clear center. Above them, a stepped chevron
points at the location. A quick repeat puts an upright warning in its place.
Retain the sender's color on the corners and the name below. The outline and
bright inner edge keep the shape readable independently of that color. Only
the outer marks move during the pulse. Preserve the off-screen bearing.
No added input, setting, dialog or persistent mark is needed.

In the first guest view a nearby player's name ran across the symbol. Keep
the target fixed and lift only the obstructing name above the occupied space.
At the top edge prefer the nearest free side. Return to the normal head
position when the ping expires or the player moves clear.

A middle press on a loose item still belongs to the native item interaction.
Point beside it to identify the pickup, or let an item move into the marked
space. The overlay must leave subsequent pickup and other gameplay input
available. Check the point from the other player's view too.

## Acceptance

1. Compare the current and proposed pings over small items, hazards and
   busy terrain at representative screen sizes. The new mark is larger
   and easier to find. Its outline and pixel scale fit the surrounding art.
2. Have a teammate identify the marked object and its exact location while
   the ping is visible. Check contrast on light and dark backgrounds and
   ensure the object stays recognizable as the camera moves.
3. Verify that ordinary and urgent marks remain visually distinct. On both
   clients check the initial placement, quick repeat, retargeting and fade.
   Record the build, visual comparison and task results.
