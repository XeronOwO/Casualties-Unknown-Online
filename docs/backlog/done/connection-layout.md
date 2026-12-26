# Connection mode layout

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 3

## Design

[Online window](../../design/surfaces/online-window.md) in `docs/design/surfaces/online-window.md`.

## Expected outcome

Switching between Steam and direct IP should keep the connection task in place. The Steam status currently disappearing above it shifts the whole page. Consider keeping that status in place or moving it into the Steam area.

## Player journey

Before joining or hosting, a player can compare Steam and direct IP, then
switch back without chasing the switch with the pointer or retyping an
address. A player using direct IP should not mistake Steam availability for
a requirement. Status details belong with the transport they describe.
Keep the mode choice and shared controls in place, let long explanations
wrap below the choice and keep the matching actions reachable. A hidden
address field must stop accepting keystrokes. Check both languages and
repeat the switch in a compact window.

## Run sheet

- [x] Compare both directions, long status messages and small windows. Preserve entered values and relevant focus.
- [x] Check that the visible status is meaningful for the selected transport and the action stays reachable.

## Delivery and evidence

The mode switch now precedes variable status text. Steam details follow
the Steam actions. Direct IP keeps its own errors and address. Leaving a
session clears the last ping before the window can display it again.
A session regression test caught the stale sample before the fix.

Run `connection-layout` on a fresh IP pair with the Acceptance build
`0.1.0+256c687abd61f14506463ef6e6930c7e2db59737-dirty` (SHA-256 prefixes
GameAdapter `B1F170C2F5C0`, Runtime `A00CE06D3068`, Plugin `218A05E055FA`).
Leave on the guest, focus and edit the forms, trigger an invalid lobby
message, switch both ways with the pointer, then rejoin the same host.

- At 1280 by 770 in English the button centres stayed at x 363 and 492,
  y 526. At 960 by 540 in Chinese they stayed at x 275 and 349, y 369.
  The longer direct address and invalid lobby entry survived the switch.
  The hidden field lost focus. Both join actions remained in view.
- The guest saw no old ping or Steam error on direct IP. The host dropped
  the departing peer and accepted its return to the running game.
  Both host warnings concerned that departure. A guest warning concerned
  an example item with no use handler.
- The platform was offline. The check covered the localized help, offline
  status and validation error. Live platform errors were not injected.

The solution built, 1,197 focused tests and 948 repository checks passed,
and the changed C# files passed the format check.
