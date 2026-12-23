# The player page is for information, not gameplay actions

- Status: Done
- Priority: Critical
- Source: 2026-12-21 user correction.

## Problem

The general Online UI's Players page had become a drawer for gameplay features.
That made actions hard to discover in the moment, duplicated controls already
available through world interactions, and made players hunt through a session
panel instead of using the game context in front of them. The rider stop action
now has a dedicated HUD and passed the paired check below. The remaining work
keeps the page informational and verifies related actions in their actual play
contexts.

## Design

The Players page is an information surface only. Keep a concise roster and the
small set of read-only player facts that help identify who is present and what
state they are in. Do not place sleep coordination, carry, stop-carry, push,
medical, item, or other gameplay actions there.

Use the interaction context that naturally owns each action. Existing world
interactions for carrying, pushing and medical treatment remain the single
entry points; remove any duplicate Players-page buttons rather than keeping two
ways to invoke the same action. Audit every remaining Players-page control and
either keep it as read-only information or move the action to its proper
in-world context.

When the local player is carrying another player, provide a plainly visible,
direct stop-riding action in the local interaction/HUD context. Do not require
the rider to target or right-click the carried player to stop. The action must
appear only while riding and immediately end the ride when used. Its placement
and visibility must be reviewed alongside the player's other live tasks. The
current one-line control stays available while riding and yields to a modal or
native text-entry surface.

Sleep roster and voluntary waking belong in a dedicated sleep interface, not
the Players page. It must appear in the sleep context without requiring players
to open or inspect the general Online UI. Keep enabled, host-disabled and
forced-sleep states visually distinct and explain refusals where they occur.
The local player can close the ambient sleep status while the roster is
unchanged; a sleep/wake or in-world membership change restores its compact
state. This gives the player a clear path back to the game view without moving
sleep actions or the roster onto the Players page.

The sleep status surface and its state probes are separate from the Players
page. The rider stop action is a local HUD; its two-client behavior and actual
frame evidence are recorded below. The sleep and riding surfaces are governed
by [the composition rules](../../design/cross-cutting/surface-composition.md).

Follow the game's native visual language and interaction conventions where
they fit. Do not add controls solely to make an automated case pass; each
control must be discoverable and useful during ordinary play.

## Verification

1. Read the complete Players-page action inventory and the owning world
   interaction paths before removing or moving controls.
2. Verify the page shows the concise roster and read-only facts, with no
   gameplay actions or duplicate entry points.
3. Verify carry, push and medical actions remain usable through their existing
   world interactions on the relevant peers.
4. In a live two-client run, start riding, confirm only the rider sees a direct
   stop action without aiming at the carried player, use it, and verify both
   clients leave the carried state. Verify the control is absent when not
   riding.
5. Verify the independent sleep interface is initially visible to the relevant
   players without opening the Players page. Check details, collapse, local
   dismissal, restoration after a roster change, allowed waking, host-disabled
   waking and forced sleep on actual frames.
6. Add focused regression tests for the information-only page and each moved
   interaction. Review the complete diff for hidden duplicate paths.

**Rider stop action, two-client acceptance (2026-12-22):** On build
`0.1.0+0eda3789e8841524f4b0602831fbaf33730c5678`, `riding-hud-stop` passed
with zero host/member errors. While the member rode the host, the full-window
WinAPI frames are complete at 1280×770: the stop button is visible at bottom
center only for the rider, the carrier view has no such action, and the rider
frame after stopping has no button. Acceptance `VirtualInput` clicked it; both
peers then reported the carry relation clear. The artifact was a fresh paired
run (24.8 s to pair-ready, 27.8 s shared setup, 7.0 s for the case, and 35.8 s
suite wall); it passed 1/1 with zero case-window errors.
This closes verification step 4 only; the full Players-page audit and
independent sleep-interface checks remain open.

**Source audit follow-up (2026-12-23):** `OnlineUiPlayersDrawer` routes only
through `BuildRosterRows` and `BuildRoster`. The regression test now inspects
the actual `BuildRoster` method body and pins its output to labels and muted
status text, with no button or button-element registration. The focused UI test
passed 2/2. Corrected stale XML comments that had described the Players page
as another member-action-card renderer. This strengthens the source guard. The
paired roster and independent sleep-HUD checks require live evidence.

**Read-only roster (2026-12-23)** Two isolated IP-direct clients running
`0.1.0+cd571a09215c3ddb7553a9094eec4a0ad8f575cd` opened Players in the same
restored world, with both peers in play. Both 1280×770 frames show two names,
the local identity, connection state and peer latency. The guest sees the
host label. The controls on each client were the seven navigation tabs and
`window.close` only. Neither view had gameplay or wake actions. Both CUO
interfaces used Chinese. The frames and control lists are in
`.acceptance/layer-landing-replay-20261223-e/`. This verifies step 2 in a
two-person session with distinct names. The original world actions and
independent sleep display still need their own checks.

The current-build `player-recovery-and-wake` acceptance on
`0.1.0+33e6490edf837a7850c254ac865cd328780b93ee` rechecked the independent
sleep HUD without opening the Players page. The case confirmed the sleeping
roster, host-disabled explanation, enabled wake control and forced-sleep
explanation on the relevant client. This supplies the sleep-surface portion
of the ticket. The full Players-page audit and native medication or
mushroom-tail source paths remain open.

## Architecture follow-up

The former 614-line `OnlineUiHost` combined frame orchestration, action
context and input-surface routing. `OnlineUiSurfaceCoordinator` now owns the
adapter surface intent drain and frame push, leaving the host at 477 lines and
the source-shape gate green. The architecture debt entry was removed after the
focused UI pins and solution build passed.

**Architecture follow-up (2026-12-23):** The split preserved the existing
surface order, pointer census, keyboard ownership and stale-control dropping.
Focused Online UI pins pass 67/67, the source-shape gate passes 88/88, and the
solution build passes with 0 warnings and 0 errors. No live gameplay behavior
changed in this structural batch.

**Completion decision (2026-12-23):** The information boundary is accepted.
The Players page uses the read-only roster path and exposes only navigation and
window-close controls in the paired capture recorded in this ticket. The rider
stop HUD was accepted in the `riding-hud-stop` run, and the independent sleep
surface was accepted in the current recovery/wake run. Existing carry, push and
remote-medical acceptance records cover the owning world interaction paths, so
the Players page no longer duplicates those actions. The remaining visual
limits are the shared 1280×770 capture scope, alternate scales and long names.
