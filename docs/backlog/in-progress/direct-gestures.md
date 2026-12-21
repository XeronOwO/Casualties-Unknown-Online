# World markers and quick pickup

- Status: In progress
- Priority: Medium
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 3 | visual + machine | Show a circular pulse, urgent double-click exclamation and direction arrow to another player. Verify on-screen, off-screen, expiry and a single urgent result. |
| 14 | machine + visual | Use middle mouse for quick pickup without a simultaneous ping. Cover empty ground, unavailable/full, held input, map, modal UI and normal item custody. |
| Follow-up | visual + machine | Compare native right-drag onto self with dragging a ground item onto a teammate. Reuse the rounded target highlight and timed inventory opening where possible. Verify cancel, switch target, move out of range, denied access and exactly one transfer to the requested slot. |

## Verification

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
This verifies report 14 for one available standalone item and the paired
custody path only; empty ground, full inventory, held input, map/modal UI,
unavailable items and native right-drag transfer remain pending. The paired
visual marker path is also development evidence, not clean-commit acceptance.

## Architecture follow-up

The Acceptance input patch registry has grown to 628 lines while mouse-wheel support was added. This ticket owns separating Harmony installation from query answering so native gesture verification remains small and independently testable.
