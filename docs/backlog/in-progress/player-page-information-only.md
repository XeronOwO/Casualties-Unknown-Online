# The player page is for information, not gameplay actions

- Status: In progress
- Priority: Critical
- Source: 2026-12-21 user correction.

## Problem

The general Online UI's Players page has become a drawer for gameplay features.
That makes actions hard to discover in the moment, duplicates controls already
available through world interactions, and makes players hunt through a session
panel instead of using the game context in front of them. The current riding
flow is especially poor: a rider has no clear stop-riding action and must
right-click the carried player.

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
appear only while riding and immediately end the ride when used.

Sleep roster and voluntary waking belong in a dedicated sleep interface, not
the Players page. It must appear in the sleep context without requiring players
to open or inspect the general Online UI. Keep enabled, host-disabled and
forced-sleep states visually distinct and explain refusals where they occur.

The sleep status surface and its state probes are now separate from the Players
page. The rider stop action is being moved to a local, automatically shown HUD;
its current implementation and two-client acceptance still need visual review.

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
5. Verify the independent sleep interface is visible to the relevant players
   without opening the Players page; check roster changes, allowed waking,
   host-disabled waking and forced sleep on actual frames.
6. Add focused regression tests for the information-only page and each moved
   interaction. Review the complete diff for hidden duplicate paths.

## Architecture follow-up

The 614-line `OnlineUiHost` still combines frame orchestration, action context and input-surface routing. This ticket owns splitting those responsibilities while removing gameplay actions from the Players page; keep the architecture record until the split and affected UI acceptance pass.
