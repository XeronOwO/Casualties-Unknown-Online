# Story presentation

- Status: Done
- Priority: Medium
- Playtest 2027-01-01 · Cases 48, 50, 52 and follow-up on shared transitions

## Design

During the conversation, each participant should still recognize the other
character under the same light. When danger begins, the room should change
on both screens at the corresponding story beat. Compare the walls, distant
background, lights and characters separately against the native sequence.
Leaving the room or starting a new world must clear the alarm.

Check the pulse over time on both screens. In particular, a dim lamp
that stays red for several seconds can pass a single colour check. Compare
one fixture and its pool of light through two cycles at normal and low
frame rates. Keep the game's ambient light presets, portable lights,
blackout timing and colour curve intact.

While a cinematic takes over a player's screen, keep world labels out of
that view. A teammate still in control needs the usual location cues. Check
entry, a natural finish, skipping or interrupting playback and returning to
play. Keep useful names during ordinary dialogue where the player can move.

At the end of the penultimate layer's story, the first person to finish
should keep seeing the closing shot until the group can move on. Show a
compact count of finished participants out of everyone taking part. Hovering
over it reveals who is still watching. People reading the story should be
free to finish at their own pace. Apply the same treatment wherever a story
ends in a shared wait. Preserve independent choices and individual exits.

See [`docs/design/surfaces/world-overlays.md`](../../design/surfaces/world-overlays.md).

## Run sheet

- [x] **48** — Trace a host turning solid grey during scientist dialogue and recovering after the scientist dies. Check both viewpoints and distinguish native tint or lighting from stale character rendering.

- [x] **50** — Compare the native laboratory alert background with the red ceiling lights after attacking the scientist. Match intended danger lighting through escape, including reset.

- [x] **52** — Inspect visible player names during the final escape and audit other story sequences. Hide inappropriate overlays during story playback and restore them reliably on completion or interruption.

- [x] **Shared transitions** — Check both orders of completion, normal playback and skipping, late arrivals, disconnects and interrupted transitions. Verify the closing shot, live progress and hover list, then a single clean transition without revealing the playable world in between.

## Findings and checks

The native assembly fingerprint starts with `5F6C7BB747CD`. Two isolated
IP clients ran Release `0.1.0+62b5de1cab6d989d68090dd8b6622ca67e04b242-dirty`.
Both installations matched all 68 files. The alarm and overlay checks used
Game Adapter `B088DF9AB3E0`, Runtime `03ECD33E1519` and Acceptance
`9AA9F419684C` (SHA-256 prefixes). The final surface check used Runtime
`0E3B9E6AE2F8`, which keeps the list position across identical updates.

- **48.** Compare `lab-lighting` on both peers during the conversation,
  the blackout and the alarm. Both Expedition rigs kept 15 visible
  limbs, the native limb shader and the same base tint. The reported
  brief solid-grey body did not recur. The field log cannot reconstruct
  its material at that instant. Comparison with native limb updates did
  identify two differences. Remote unfurred and prosthetic limbs now
  omit the wetness layer and prosthetic damage follows the native
  multiplier. Limb tests cover both. Neither finding proves the cause of
  the transient grey appearance. The escape reaction also used two
  speech paths. It now follows the same single local playback as the
  preceding dialogue. The initial material comparison used Release
  `0.1.0+51fe9e573bd7cecd8ed0d5769c3ca4dc7255703e-dirty`, adapter
  `B0339C4EC99A`. Both perspectives were checked again on adapter
  `C9B1BB867441` before the lamp timing change.
- **50.** The native escape clock starts a blackout after two seconds,
  then a red pulse after 6.25 seconds. The red channel travels between
  50 and 255 over a roughly three-second cycle. The background tint
  remains independent. Native ambient intensities of 0, 0.12 and 0.4
  leave progressively more neutral light on the wall. With the same
  viewpoint and fixture, the red channel of a 16 by 16 wall sample
  ranged from 0 to 63 at zero ambient light and 65 to 88 at 0.4.
  No extra screen tint or change to the preset is needed.
- All 46 scene lamps belonged to the laboratory. The native update
  touched just four per frame, leaving each fixture on its previous
  colour for up to 12 frames. Under a frame cap the observed fixture
  showed only four distinct levels in six seconds. The online adapter
  now applies the native colour to the registered lamps each frame.
  At similar throughput the same check recorded 39 successive samples
  spanning both rises and falls. The field log has no frame-by-frame
  light values, so the original frame rate remains unknown.
- `last-layer-gate` passed from a guest's shot through the blackout,
  two local jumps and their remote counterparts, the alarm and cargo
  extraction. The rendered cycle covered 20 host frames (60–245) and
  91 guest frames (65–241), with no split between fixtures on either
  screen. A separate cycle covered 279 host and 342 guest frames with
  the same agreement. Sample takeoff on the two clients before the
  first network read can miss the ascent. The checks still require a
  consumed bind, positive local velocity off the ground and upward
  movement of the other client's matching body.
- **52 and shared transitions.** The surface, escape and group biopod
  routes keep their last native page until loading or the personal
  outcome covers it. A personal exit and the other side of a split
  party remain independent. A full-screen story suppresses labels
  and pings locally, including the fade after the game clears its
  cinematic flag. Ordinary speech still leaves the other player visible.
  Session and layer resets discard retained pages and reader lists.
- On adapter `C9B1BB867441`, `lab-chipped-host` and `lab-all-chipped`
  passed. A guest finishing the surface story first saw 1/2 and the
  remaining reader on hover. All 3,529 observed frames kept the page
  and hid player labels until loading. A host-first check caught one
  frame with a label during the fade. After the fix, `lab-all-unchipped`
  and `ending` passed. The host saw the count, a name only on hover
  and no page gaps or labels in 1,100 frames through loading. Both
  clients reached the lab and recovered their ordinary nameplates.
  A fresh lab starts with white lights. No alarm state is kept across
  rooms. These runs used native text reveals, skip steps and story
  transitions. They did not time a full unassisted reading.
- The three-member simulation in `StoryPartyTests` checks individual
  finishes, periodic reports, a departure and reset. The other route
  tests cover late arrivals, changed roles, stale updates and retry.
  Larger parties and mid-story disconnects were covered in logic,
  not in the two-client run. Both clients must use the updated story
  message for the participant and pending lists.
- Solution build passed without warnings. All 9,107 functional and
  1,010 normative tests passed. The 358 focused checks passed again
  after stabilizing list pagination. Solution format passed.
