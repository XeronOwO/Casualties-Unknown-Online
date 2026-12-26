# Spectator visibility rules

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Suggestion 2

## Design

[Spectator](../../design/mechanics/spectator.md) in `docs/design/mechanics/spectator.md`.

## Expected outcome

Dead, unconscious and sleeping players, and others in equivalent incapacitated states, should be able to enter spectator view as a normal multiplayer feature. Give the host control over visibility to limit scouting. Move the followed player’s screen effects and critical sounds to multiplayer rules.

## People and transitions

The host chooses whether incapacitated players can watch teammates, whether
they may roam independently, and whether following includes the target's
screen effects and critical sounds. Members can read these limits. No one
needs a cheat grant to use a view allowed by the host.

A player who falls asleep or loses consciousness can choose to watch, switch
teammates or return to their own body while waiting. The decision must not
wake the player, prevent a requested wake-up or take control from a teammate.
The same opportunity lasts through death until revival. The player needs to
know who they are watching and how to return. In free view the camera is
independent and all target effects and critical audio stop immediately.

Apply restrictions as soon as the host changes them. If a target leaves,
let the observer choose another eligible view without leaking the previous
target's senses or granting free movement. Recovery restores normal play.
Explicit game modes have priority. Ending an override returns control to the
rules and the actual condition of the body.

## Decisions and findings

Normal observation defaults to on. Free camera defaults to off because it can
reveal areas outside a teammate’s view. Following includes the target’s
effects and critical audio by default. Admin, `/gamerule` and rule templates
use the same three values. A joining member waits for the announcement.
See [spectator controls](../../design/mechanics/spectator.md).

The old shader and blackout patches read the HUD body even when the local
preference was off. The camera position patch also pinned a free camera to
the target. Screen effects now have a separate source, and free view gives
movement back to the native camera. A change of view clears the old source
and its audio. Independent use of `/freecam` previously bypassed all of these
checks. It now requires cheat permission outside observation and follows
the regular camera rule while watching. A command override survives revival
but ends on `/gamemode survivor` or leaving the run.

## Run sheet

- [x] Cover entry, switching targets, loss of a target, waking, revival and exit. Test visibility limits and effect and sound policy for each state.
- [x] Provide a separate host permission for free camera. Suppress target effects and sounds throughout free view. Verify `gamemode` keeps working and takes precedence, including transitions back.


## Verification

The December 27 local runs used owned IP sessions and fresh profiles. All
three processes reported build `0.1.0+7612189acf1e9e9b80b50af9f3363509a579d5b1-dirty`
and 375 verified patch targets. Deployment matched 58 files. SHA-256 prefixes
for the final camera and rule checks were `AB2087B293A6` (adapter),
`852FD023E0E6` (runtime), `6A92C8F936F5` (plugin) and `88755ED55EDC` (acceptance).
Use the [acceptance workflow](../../acceptance/workflow.md) with the named
cases below. Selecting `two-member-spectator` also launches the second guest.

- `spectator-rules` passed. With member cheats off, the guest could not start
  an independent camera. The guest watched during a voluntary nap, returned
  still asleep and later used Wake up while watching. Forced sleep retained
  its own restrictions. The guest also followed while unconscious and from
  death. Recovery and revival returned control. Both camera commands respected
  the free view restriction. Turning off ordinary observation ended a watch.
  The host promoted an ordinary watch to an explicit mode, recovered, used
  free view despite the restrictions and returned to survivor mode. Target
  death ended the subsequent ordinary watch.
- With a critical target, guest blackout and blur were 0.323 and 1.139 and
  the crisis source was playing. Both values reached zero and the source
  stopped on disabling effects. Re-enabling restored them. Free camera kept
  them off while the arrow key moved camera X from 0.220 to 2.528. Revoking
  free camera restored following. The probe measured audio source playback only.
- `spectator-options` passed. An English host and a Chinese guest saw editable
  and read-only rules respectively at 1280 × 770. All six label hovers
  showed in-bounds explanations, passed pointer input through the explanation
  and dismissed on exit. A compact sleep HUD kept the wake action separate.
- `two-member-spectator` passed. A sleeping host watched one guest, switched
  to the other using the HUD, lost that target on departure and selected
  the remaining guest. No command mode or free movement was granted. The
  alternate client logged one unrelated example item declaration warning.
- `spectator-presentation` passed on the preceding build of the same change
  (adapter `07000BB3F9F9`, runtime `9536B828D7E7`). It checked limb status,
  pain, actual world sounds, blackout, ECG, input isolation and release.
  The final run exercised the updated camera permissions. The personal
  ending sequence was not replayed.

The first HUD probe read a button before layout completed. It now checks for
stable screen coordinates. Virtual arrow keys now reach the native console's
movement loop. Both failures were resolved in the runs above.

The solution built with no warnings. All 8,336 functional tests and 948
normative gates passed, as did formatting for changed C# files. The default
entry answer with a two-byte checkpoint ID grew from 222 to 228 bytes.
Only fields 21 through 23 of the existing host rules message were added.
