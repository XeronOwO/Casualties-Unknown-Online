# Composition of player-facing surfaces

This page governs how CUO and the game's own interfaces share one screen while a player moves, treats a teammate, uses a command surface, or waits on a session state. A surface is judged in the task the player is doing with it, including the other information and input needed at the same time.

## Rules

- Start from the player's task, location, current state and simultaneous activity. The root working agreement requires the review to establish what the player can and needs to see, what gets displaced, and how input, feedback and recovery behave. Source structure and control visibility are not sufficient evidence of usability.
- Give the active task its screen and input. The start gate owns the screen while it waits. The native game console and CUO command console own text entry. CUO's modal Online window owns its controls. Passive roster, riding and world-marker layers must not cover a higher-priority input surface.
- When a modal or native text-entry surface hides an ambient gameplay HUD, return to a concise state after the foreground task ends. Do not reopen an expanded roster automatically. Preserve the underlying game state and keep the player's next recovery path discoverable.
- Keep ambient status low in density while the player is doing something else. A persistent ambient surface needs a visible way to dismiss it and a defined restoration condition. The sleep roster starts as a compact count, expands only when requested, and can be dismissed locally while its roster is unchanged. A sleep/wake or in-world membership change restores the compact count. Keep the local voluntary wake action on that surface. Explain host-disabled and forced-sleep states there as well as in the expanded roster.
- Keep a contextual safety action directly available while its state is active. The riding HUD offers one direct way to get down. Hide it while a modal or native keyboard task owns the screen, then restore the one-line action if the ride still exists.
- A user-open panel needs an evident way back to play. The Online window and command console can close, the quick panel can close, and the player context menu can be dismissed. A panel that cannot close or collapse must justify its continuing screen cost by the task it supports.
- Review surfaces together in representative gameplay states. Check long names, both supported languages, native HUD regions, overlapping state combinations, foreground input, dismissal and restoration. A screenshot of one state or an automated visibility assertion only supports that captured claim.

## Current co-visibility behavior

| Player context | Foreground task | Other CUO surfaces |
|---|---|---|
| Start gate waiting | Read the gate and continue when ready | Gameplay panels and world overlays are hidden |
| Native game text input | Type into the game's own field or console | Sleep and riding HUDs and world overlays are hidden; they return after focus ends |
| CUO command console | Type, complete or send a command/chat line | Sleep and riding HUDs and world overlays are hidden |
| CUO Online window | Manage the session | Sleep and riding HUDs are hidden; the window remains the foreground surface |
| Teammate sleeping during play | Continue normal movement and inspect sleep coordination when needed | A compact count is initially visible, can be dismissed locally, and returns after the sleeping roster changes; details expand on request and can be collapsed |
| Local player riding a teammate | Continue riding or stop immediately | One direct stop-riding action is available to the rider only |

## Who judges

Visibility and expansion are local presentation choices. A local client uses its own modal and input state to compose its screen. Host-authoritative game rules still judge shared actions such as stopping a carried relation; a hidden or expanded interface does not change that authority.

## What travels

Panel expansion and visibility do not travel between peers. Sleep, rider and carried-body facts continue to use their existing game and CUO state paths. Each player composes the same shared facts for their own task and screen.

## Records

- The root [working agreement](../../AGENTS.md) states the player-task-first UI review rule.
- The [sleep mechanic](../mechanics/sleep.md) and [sleep HUD](../surfaces/sleep-hud.md) define sleep presentation and waking.
- The [riding HUD](../surfaces/riding-hud.md) and [player-page ticket](../../backlog/in-progress/player-page-information-only.md) keep the stop action with the rider's current task.
- The [sleep ticket](../../backlog/in-progress/player-stamina-recovery-and-sleep-wake.md) carries the live sleep and UI verification scope.

## Gaps

The current local capture covers 1280×770 and Chinese/English player text on one owned two-client setup. It does not establish layout across all supported UI scales, long names, other native dialogs, or physical display sizes. The owning acceptance records must state these limits rather than generalize from one capture.
