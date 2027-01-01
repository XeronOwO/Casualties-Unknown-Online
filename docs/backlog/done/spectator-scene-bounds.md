# Spectator view

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 13, 26

## Design

Following someone at the edge of the world should show the same playable
area that a normal camera can show at that zoom and screen shape. Moving
to the next target, using the free camera or leaving the view must not
leave a line from the previous view on screen. A current radiation warning
must remain visible where the game normally shows it. Check both directions
of a host and guest pair and the transition back to the local body.

See [`docs/design/mechanics/spectator.md`](../../design/mechanics/spectator.md).

## Run sheet

- [x] **13** — Compare a host following a guest with the reverse direction. Trace the fixed radiation line at the upper edge that can persist in one direction and fade in the other. Verify target changes and leaving spectator mode.

- [x] **26** — Match the normal camera limits at the bottom of the world and other boundaries. Check different zooms and aspect ratios for unintended black areas beyond the map.

## Result and evidence

Both reports came from bypassing the native camera limits. On the initial
layer the inactive line sits at y = 514 beyond the ceiling at 512. The
native view stopped at 512. Following a player at 504.615 placed the top of
the view at 528.625 on both peers. Moving away from the ceiling could hide
the line again. The fix keeps the immediate follow behavior, clamps both
axes for the current projection and clears leftover camera roll. It leaves
the radiation simulation and rendering alone.

- The sandboxed direct-IP clients ran the Release build based on
  `7b98a2f61` with this change. The 61 deployed files matched on each
  client. SHA-256 prefixes were `8073E963C8ED` for the plugin,
  `B1B56E631AB8` for the adapter and `FE15CF5D2127` for the runtime.
- **13.** The host and guest followed each other near the ceiling. The
  inactive line remained above the visible area. On activation the line
  was visible at 496.74 on the host and 496.77 on the guest.
  `spectator-rules` passed in both directions, including free view,
  revocation and return. `two-member-spectator` passed with two guests,
  switching targets and losing the current target. `spectator-presentation`
  passed movement, effects, sound and release. The case now stages pain
  on the watched limb because a randomized impact gave only 3.56 pain
  before the first read. The actual remote pain was 67.7 and the shader
  value was 0.712. The test still requires both to reach the observer.
- **26.** With targets at −509.385 and −503.648 the host and guest each
  placed the camera at −488 and its lower edge at −512. Check the ceiling
  and floor by placing a player near either boundary on a fresh 1024-unit
  layer and following from the other client. For both roles we also
  temporarily sampled the patched native positioning method at the center,
  four edges and four corners with orthographic half-heights 24, 18, 30
  and 36 at 5∶3, 16∶9, 4∶3 and 21∶9 respectively. Maximum overshoot
  fell from 83.5 to under 0.000002 units. The additional projections were
  staged in engine, without resizing the game windows.

The Release build, 59 focused tests (including eight camera cases),
1,010 normative checks and formatting checks on the changed C# files passed.
