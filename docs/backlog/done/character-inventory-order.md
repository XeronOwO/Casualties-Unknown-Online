# Inventory event order

- Status: Done
- Priority: High

## Design

[Item custody](../../design/model/item-custody.md) in `docs/design/model/item-custody.md`.

## Outcome

A player can release a carried item just as a periodic character update is due. The other player should receive the item event with its final motion before an inventory snapshot can announce the departure. Entry should register starting supplies before the first periodic inventory capture. A short hold must not discard another inventory change or delay injury handling. Leaving still requires the owner's final character state.

## Evidence

In a two-client terrain check a drill was picked up and dropped in one frame. The host committed its deferred drop, but the guest's snapshot comparison reported the disappearance. Four starting items also triggered that comparison together during entry. The logs establish arrival order at the comparison, not packet loss. The frame pump captured the periodic character before the registration and drop steps. Only some callers of the immediate report checked for an outstanding departure.

### Follow-up on December 31, 2026

With publication moved after the item steps, a second world in the same lobby still reported four departures. The new supplies had counters 5 through 8. All four warnings named counters 1 through 4 from the previous world. Reset the display cache at run entry without changing the saved character or the queued handover. Keep the comparison active within the new run.

The same pair exposed two failures after swapping roles. The host's bandage changed locally from 75% to 25% while its authoritative row stayed at 75%. The host's bag transfer also failed to move its two children. Both releases selected a teammate's slot, but neither sent an intent. In the other direction, children moved while the next character report still found stale contents. Check the release context, ownership events and displayed contents separately.

## Changes and checks

The owner now runs the periodic capture after registration and the drop flush. All immediate callers go through the same decision. While a departure or registration is outstanding the publisher remembers that a change occurred, then captures the latest state at the first opportunity. A hand swap cannot consume the regular deadline for a pending prosthetic fit. Injury reporting remains early in the frame. The exit capture and save cut retain their independent timing.

Starting a run or successfully loading one clears the old display, including for members following the host. Only participants apply an inventory transfer to a body. Everyone with a display of either player now projects the same committed event into the displayed slot or bag. The [release rules](../../design/mechanics/remote-inventory-entries.md#rules-and-states) protect a teammate's slot when a local panel takes focus during a drag.

Run `CharacterReportCadenceTests` for registration, a drop crossing a periodic deadline, multiple immediate requests, a new body, a negative timer and clock wrap. `RemoteIntentReportOrderGateTests` checks both publishing paths, the four callers that used to discard a request, the frame order and world entry. `CloneFactTableDivergenceMonitorTests` models a third observer, a repeated transfer with a sibling left behind, participant roles, a world drop and a lobby reused across runs. A real unannounced disappearance still warns.

## Direct IP checks on December 31, 2026

Both clients ran game 27388784 with Debug Acceptance `0.1.0+5115dcf00-dirty`. Deployment matched 65 files. The isolated second client logged a Steam initialization failure before setup. These runs used the IP transport. Identifiers below are the first 12 SHA-256 digits of the installed adapter.

- `39AF2C3E762B`, 326.6 s including 29.9 s of shared setup. The five entry, command, save, mounted-object and late-join checks passed. The two inventory cases failed as described above. There were 21 host and 11 guest warnings in the cases, four more outside and no in-case errors.
- `31BB7F6338F3`, 224.9 s including 30.7 s of shared setup. Starting supplies, a second world with mounted objects, late join, both directions of pairing and transfers passed. The two clients recorded no inventory divergence. The suite recorded ten host and nine guest warnings, three outside and no in-case errors. The failed run had no panel reading at release. A clear foreground in the successful run cannot identify which surface owned the original failed gesture.

### Final adapter

Plugin `D739C0DFBC8F`, adapter `4EA406BD68EC`, Runtime `D6238D33CF30` and Acceptance `C9E11A6B516A` on both clients. Repeat with a fresh owned pair and the cases below. The suite followed the normal world and save paths. The drag checks called the native release handler with a staged hit on a live slot and compared both local objects with both copies of the authoritative state. They do not measure mouse precision. Unit tests forced the timer boundaries. The live drops ran on the ordinary timer.

The first run took 332.9 s including 31.1 s of setup. There were 14 host and 11 guest warnings in the cases and three outside, with no in-case errors. The host committed two throws and two deferred drops during the drill comparison. Neither client logged an inventory divergence.

| Case | Result on this run |
|---|---|
| `starting-supplies` | The guest's four items matched the host's starting plan. |
| `world-commands` | Both players saw the saved edits. Two drills kept gravity 0 for the native control and 1 for the online command after pickup and release. |
| `save-continue` | Both views recovered the other player's four items and their colors. All 110 geyser types matched across the save, restore and native startup. |
| `mounted-building`, `late-join` | A new world in the same lobby and a member joining an existing world passed without comparing the new kit against the old one. |
| `remote-liquid`, `remote-item-pair`, `remote-container-transfer` | Failed the release precondition on the host. Each recorded the native console taking input over the displayed backpack. The forced panel conflict left both bandages at 75% and 50% on both clients. |

The native drill control calls the original spawn delegate directly. Its first cheat warning can open the console. A local panel then owns input even though a remote slot can still be the first hit. The control now restores the console and selection in its cleanup. The inventory fixture also checks both clients for a previous console before starting. The game keeps the warning and its normal achievement behavior.

### Verification after fixture repair

The same installed files passed `--owned --fresh --suite world-commands,remote-liquid,remote-item-pair,remote-container-transfer`. Total time was 286.0 s including 29.3 s of setup. Both clients verified 382 patch targets. The console was closed before the native command, opened during it and closed afterwards. The previous selection was restored. The online command left the console closed. The three inventory cases did not need to close a leftover console.

| Case | Seconds | Host / guest warnings | Observations |
|---|---|---|---|
| World commands | 73.9 | 6 / 3 | Both drills retained the expected gravity. Neither client reported a missing inventory event. |
| Liquid | 86.5 | 3 / 3 | Both operators cancelled, lost permission, selected a quantity and poured quickly. Owner and operator readings agreed, including after rejoining. |
| Item pairs | 71.5 | 3 / 2 | With the crafting panel covering a remote slot, neither player lost bandage condition. Retrying the same gesture without the panel changed 75% and 50% to 25% and 100% in both directions. Tweezers, battery insertion, removal, reuse and the rejoined flashlight passed. |
| Container transfer | 20.9 | 0 / 0 | Both directions moved two children into an empty bag, one into a nearly full bag and none into a full bag. Both clients agreed on the parent and remaining children. |

There were three more warnings outside the cases and no in-case errors. Warnings included test content, reconnects, empty carried sets during restaging and temporary differences between objects and ownership rows. Both final custody samples had zero mismatches. Neither client logged a character inventory divergence. Both processes closed and the launcher verified both configuration restores. The third observer was exercised by code tests only.

## Run sheet

- [x] Cover a due report overlapping a drop, an immediate request, a new session and the clock boundary.
- [x] Check all ordinary inventory sends at their common source. Keep the exit snapshot and the divergence diagnostics.
- [x] Exercise both players, item use, entry and recovery. Record which races were forced and which observations depended on timing.
- [x] Start a second world in the lobby. Check both directions of combining items and moving a whole or partial container, including the next character report.

## Three-player follow-up

On 2026-12-31, `two-member-container-transfer` passed in 97.8 s and the original `remote-container-transfer` passed in 17.3 s. Use the owned fresh IP run with those two case names. Shared setup took 30.9 s. All three clients ran game build 27388784 with the 65 verified files of the All acceptance edition at `0.1.0+769b39dce-dirty` (SHA-256 prefixes for the adapter `756F44782D1198B2`, runtime `DB198CF7379C2728`, plugin `FD9117ED5F04269C` and acceptance assembly `2C6EF5E9E5B07F3E`). All three verified 382 patches.

- With the host watching, one guest moved two bandages to the other guest's empty duffel. The open panel went from zero to two buttons without reopening.
- With the second guest watching, the first guest moved one of two bandages into the host's four-item bag. The same five buttons stayed in order on a retry against the full bag. One bandage stayed in the source.
- The second guest saw an empty bag, left and disappeared from the host roster. Only then did the host transfer both bandages. On return with the same identity the observer saw both on the first opening. Each checkpoint compared three ownership tables, the owners' slots and ordered contents, both displayed bags, unique copies and the native panel's item references.

The setup positioned the second guest, opened the displayed bag through the native container entry and staged the release against a visible button. These checks cover the resulting state and display. They do not measure pointer accuracy, public Steam transport or perceived sound. Both isolated guests reported Steam initialization errors before the direct session. There were no in-case errors. Custody warnings during entry and absence included the absent guest's duffel and two bandages. Final samples agreed on all 376 objects on every client. All three processes exited and all configuration restores passed.

## Reopened after the January 1 log review

- [x] Repeat two grants of shotgun shells to the host followed by loading
  or consuming each shell. Twice the guest retired the displayed shell,
  then saw a snapshot add it back and another remove it 178 or 295 ms
  later. Correlate character snapshots with the carried facts and actual
  owner. Check other rapidly consumed ammunition and distinguish an
  ordering defect from a stale diagnostic. Verify unique quantities,
  held visuals and the contents of an open inventory.
- [x] Recheck physical pickup of lodged arrows on the guest. There were
  26 pairs of static-body velocity and angular velocity warnings in half
  a second. The last pair preceded a successful arrow pickup by 2 ms.
  Compare the native drag, mod flight and position correction writers.
  Identify the exact writer before attributing the warning. Cover a
  missed pickup, a successful pickup and dropping the same arrow.
- [x] Compare the original transient custody warnings at world entry,
  inventory restoration and ingredient consumption with settled state.
  Check drop corrections across layers, including positions still apart
  at teardown. Repeated issues must remain diagnosable. In particular,
  inspect the suppression of repeated settle and snap diagnostics.

### January checks

An observer with the backpack open should see one shell leave each
time the owner loads one. Changing hands, a delayed snapshot and the
next grant should never bring a consumed item back. An arrow that
lodges in terrain must remain available after a missed grab. Picking
it up and dropping it should leave exactly one usable arrow. Check
whether an empty registration on rejoining actually lost contents
or followed a legitimate departure. A world item settling in a new
layer must not inherit an old correction or a muted diagnostic.

### Findings and verification

The January shell IDs each arrived in a committed grant. In both
cases the combine retired the shell and the immediate character report
then counted seven items while the standing display had six. The next
periodic report returned to six. Native loading calls Destroy, which
leaves a child in the slot until frame end. Reproduced on two shotgun
shells and a pistol cartridge before the change. Consumption now
belongs to the specific object until destruction, including when
another craft starts in the same frame. All character and registration
captures, product contents and digests exclude spent objects.

PlayerCamera.FixedUpdate writes linear and angular drag damping on a
simulated body within ten units. Three isolated invocations on a
static body produced three pairs of Unity warnings. Arrow contact
already stops the body before setting it static and the position
follower checks the body type. The camera now leaves a static drag
alone. A contract test checks that the native step has no other writes.

- The four original custody comparisons covered starting items, three
  building drops, a spent fruit and eleven restored items. Each next
  comparison agreed within 1.02 seconds. A separate empty registration
  followed four committed drops and consumption of the final bandage
  before disconnect. The old check compared the bag against a previous
  maximum. It now compares with roots the kernel currently assigns to
  that player. Repeated conflicts remain visible.
- The old teardown summary retained stale distance bands. Two summaries
  at the last exit described the same item, last observed more than
  four minutes earlier. They cannot establish an actual exit position.
  Each correction now records its distance independently. Support,
  departure, movement, layer change and session end have distinct
  outcomes. The next layer starts without old targets or drop protection.
- Run `carried-ammunition,item-restings,layer-arrival,crafting-outcome`
  on two isolated Direct IP clients. Both verified 61 files from the
  Release acceptance build based on `1829e570f` with these changes.
  Game Adapter SHA-256
  `46EDD3A113D64E962E0BFDF9B26231591A87AA6A87113B0F93DCF231C0EC0F13`.
  All four cases passed. With the guest viewing the same backpack the
  host loaded two shells, a pistol round and a rifle round. All four
  still occupied a native slot at combine return. Loaded counts rose
  once each. No spent round returned on the observer. Carried contents
  and new layers through layer ten converged. The offline clients
  reported Steam initialization failures before Direct IP setup.
- In a clear lane with a wooden floor and wall, drop a plastic arrow
  and give it a velocity of (48, 2) toward the wall. Both peers saw
  the same pin at (41.513, 368.635). A guest pickup at 20.5 units
  left it pinned. Within reach, set the camera drag to that shaft and
  invoke 26 native fixed steps. Neither peer logged a static write.
  Normal moving drag still multiplied both velocities by 0.85.
  After pickup and release each peer showed one world shaft with the
  original identity and condition 0.98471. Their measured positions
  were 0.0002 units apart. This stages the flight and drag directly,
  without testing mouse aiming or the feel of a bow release.

The Release solution built with zero warnings and errors. All 8,959
functional tests and 1,010 repository checks passed. Repeat the
inventory registration, drag physics, motion correction and capability
checks with the corresponding test classes in the solution.
