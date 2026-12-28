# Make location pings easier to spot without covering the target

- Status: Done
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

- [x] Keep the selected point visible on top of a small object, a hazard and mixed terrain.
- [x] Verify shape, contrast, clipping, quick repeats and their new location on both peers.
- [x] Check pointer ownership, camera movement, screen edges, expiry and cost.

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

## Verification

The original request covered size, pixel style and the ability to see what was
marked. In the previous renderer (`625086831`) the 30-unit dark disc covered
the target even as the surrounding ring faded. The replacement frame spans
60 to 72 units. All six on-screen frames leave the central 30 by 30 clear.
Sampling a centered 24-unit square at 0.5, 2/3, 1, 1.5 and 2 times canvas scale
found no painted samples there. The earlier disc covered over 97 percent in
the same geometric comparison. Against dark and light gray (20 and 230 per
channel), the modeled white highlight and dark outline respectively exceeded
18 and 13 to one at peak alpha. These are geometry and color checks.

- Build `afc46b9c3` passed `direct-gestures` (26.5 s) on two owned Direct
  clients. Picking up a reachable item, rejecting a distant one, holding the
  button and dragging preserved item ownership and input. The first
  `location-pings` run passed the state checks but the guest's image
  showed a name across the warning. That led to the clearance rule above.
- Both peers then loaded `a4f6cca29`. In the first run on a dark background
  (15.5 s) the symbol remained clear, but darkness hid the target from the
  guest. The fixture in `a1ba020a4` places both players near the bandage
  and trap and compares the actual name rectangles against the frame.
  Native lighting and line of sight remain intact.
- The revised `location-pings` case passed in 15.4 s. Host and guest each
  saw exactly one marker. Both the single press beside the bandage and the
  quick repeat onto the spike landed within 0.00001 world units. No name
  overlapped any of the four captured frames. Both clients saw full opacity,
  then alpha below 0.8 and finally no marker. The point stayed clear on
  the bright landing area and on darker terrain. The native hover description
  can still cover the sender's caption on the host. Darkness can make the
  underlying sprite hard to identify even though the frame is clear.
- Release built without warnings. The 152 focused checks cover the twelve
  cached frames, bearing, edge placement, name clearance, input and timing.
  All 949 repository checks and format passed. The later fixture adjustment
  passed its build, format and recipe checks. Ping geometry uses a pooled
  view with at most 86 precomputed runs per on-screen symbol.

Repeat both cases on owned IP Direct clients. Inspect the guest and host
images at the reported point and compare the labels with the frame. The live
views were 1280 by 770. The other scales were calculated. No independent
player recognition time, Steam session or frame-time benchmark was measured.
