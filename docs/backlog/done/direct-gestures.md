# World markers and quick pickup

- Status: Done
- Priority: Medium
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 3 | visual + machine | Show a circular pulse, urgent double-click exclamation and direction arrow to another player. Verify on-screen, off-screen, expiry and a single urgent result. |
| 14 | machine + visual | Use middle mouse for quick pickup without a simultaneous ping. Cover empty ground, unavailable/full, held input, map, modal UI and normal item custody. |
| Follow-up | visual + machine | Compare native right-drag onto self with dragging a ground item onto a teammate. Reuse the rounded target highlight and timed inventory opening where possible. Verify cancel, switch target, move out of range, denied access and exactly one transfer to the requested slot. |

## Interaction design, 2026-12-25

The player is moving through a live world while either marking a location,
picking up one object or carrying it across the screen to a teammate.
The person receiving it may be moving or closing access. The current
[handoff rules](../../design/mechanics/give-and-take.md), [backpack view](../../design/mechanics/backpack-view.md)
and [overlay rules](../../design/surfaces/world-overlays.md) govern priority.
The 2026-12-21 marker frames and bandage pickup cover the normal route.

- One middle-button down edge gets one meaning. Native panels, a map or
  modal UI own their input. A world item or its label owns the edge even
  if the item is out of reach, blocked, unregistered or the bag is full.
  Holding cannot retry. Only unobstructed empty world space can place or
  upgrade a marker. Keep the five-second marker and the urgent retarget.
- In build 27388784, `PlayerCamera.HandleWhileDragging` opens the local
  ring on a body hit and `HandleRadialMenu` animates it at 8 per second.
  `playerDragIndicator` supplies the rounded world sprite. Preserve all
  three for the local character. An instant remote open while crossing a
  teammate can replace a player's target before the motion ends.
- While a local drag stays over a teammate in the world, show that same
  rounded sprite at the selected body. Fade it in over a short continuous
  hover (a quarter second, comparable to the native opening animation).
  No floating panel or extra click. Changing targets or leaving the body
  before it opens restarts the interval. Moving across a displayed slot
  or container keeps the chosen recipient. A denied open answers once
  and the next deliberate hover can try again.
- Releasing on a selected slot runs the existing single transfer, with
  ownership adjudicated by the host. Release before opening, Escape,
  own inventory, a blocking panel, loss of range or a missing teammate
  must clear the cue and prevent a stale transfer. Returning requires a
  fresh hover. Leave an explicitly opened pack under the player's control.
- Check the two sides with Acceptance input and native screenshots. Compare
  the local indicator, remote hover and final slot. Exercise canceled,
  switched, denied and out-of-range gestures and middle-button priority.
  Record code-only boundaries separately from observed actions.

## Implementation and acceptance, 2026-12-25

The item under the pointer owns a middle press even if pickup fails.
CUO modal windows now guard the whole viewport. The gesture uses the
native reach check for its item, skips departed players and keeps the
displayed destination during a slot hit. An interrupted hover loses all
elapsed time. A denied open answers once per visit.

### Visual decision

The first passing pair exposed two ambiguities in host frames 091 and
093 of `projected`. At 1.5 world units the extra outline and the native
self outline overlapped. The action text clipped both test names to the
same prefix. The native outline is now redirected to the selected body
for just the current frame after native layout. The game paints the local
indicator on all other frames. The action beside the pointer can wrap to
three lines at its existing width.

### Scope and fixtures

- The new `direct-gestures` case uses native bindings and raycasts.
  Acceptance keeps test bandages still and projects their world positions
  on each input read. In the first setup a falling item, then a moving
  camera, put empty ground under a point captured before the press.
  Neither trial establishes priority for an item hit.
- `InputPatchInstaller` now owns Harmony target installation.
  `InputQueryPatches` answers queries. Only Acceptance projects its
  staged pointer. No OS input is required.
- The native world view and the modal window are distinct targets.
  There is no standalone map panel or map binding in the inspected
  27388784 player camera, key bindings or CUO surfaces. A separate map
  panel has no live result on this build.
- Two simultaneous remote recipients are covered by `DragTargetSelectionTests`
  and `DragOpenHoverTests`. The live pair exercises one remote and self.
  The two earlier clients already cover the urgent marker and off-screen
  arrow. Both original frames were rechecked.

### Paired reading

`.acceptance/gestures-20261224-1742z/focused` ran
`0.1.0+5779d562120f2a5928aca3c7e11a419d4f6d6ffd-dirty`. Both clients verified
366 patches and the same adapter SHA-256
`2E872C4305FDE676DB4F67583C5DA892862BB74397F619DE11618CE16D20CE90`.
The case passed in 25.3 seconds. Neither client logged an error.

| Action | Result |
| --- | --- |
| Online window, then clear world | No marker on the modal. Holding on clear ground left one circle per client, gone on both after its lifetime. |
| Item hits | At distance 11 the item stayed put. A held press picked up `16A00000001` once in slot 0 and removed its ground copy on both sides. With no free slot, `16C00000001` stayed on the ground. No item press raised a marker. |
| Right drag | Crossing the body cleared the outline and left the ring closed. Releasing in empty space left the item on the ground. Denial logged once. A fresh hover after access returned selected the peer. |
| Readability | Host 089 shows the native outline. Frame 094 shows a single outline on the other player. Frame 104 wraps the centre message with the full name. Frame 105 shows the give action and full recipient before release. Frame 110 shows the local ring after targeting self. |
| Slot handoff | The host captured one give of `16B00000001`. The guest committed one pickup in the requested slot 0. The sender retained no copy. The guest agreed with all 368 final item rows. |

Three host warnings correspond to the far refusal and two releases into
empty space. The guest warned about empty registration after its initial
four items were cleared by the fixture. The first automated slot reading
still showed the previous centre action. Frame 105 confirms the next
displayed action. The case now waits for the caption to change as well
as checking the hit and truncation.

## Earlier verification

**Reports 3 and 14, development probe:** On 2026-12-21 a boxed IP-direct pair ran
`0.1.0+6dad0ff25ea3477bfead6bcc8c68008aca748d00-dirty`. A middle-click
created one normal `Circle`; the probe observed it expire at about five
seconds. A double-click upgraded that marker to exactly one
`Exclamation`. The host window showed the pulsing ring, exclamation and
direction pointer; the guest's separate full-window capture showed the
off-screen direction arrow and the sender's name. Captures use the repository's
Win32 window-capture script: `../../.acceptance/direct-20261220-journey3/host-marker-double.png`
and `../../.acceptance/direct-20261220-journey3/guest-marker-double.png`.
The same paired build then spawned a native bandage through the game factory.
The guest middle-clicked it with a clear world hit, no CUO overlay and no
radial menu; the guest body gained one bandage and both clients' world-item
lists no longer contained that instance. A prior controlled pass also confirmed
that the gesture is not consumed as a marker when an item is under the pointer.
