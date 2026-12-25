# December 20 playtest follow-up

The December 25 scope review compared the original 22 reports and additions with their implementation.
Reports 4 and 9 and follow-ups 10 and 11 required corrections. Each link retains the earlier build evidence.
Later command requests reused numbers 10 and 11. The original reports concern bodies and carrying.

## Reports

| Report | Result and evidence |
|---|---|
| 1 | [Movement and body ownership](../../backlog/done/direct-body.md) — `HostVitalsInputScope` isolates pose and movement per owner. `TrapStateActions` and `FluidPresentationApplication` isolate shower effects, drag, currents and the meter. Native ragdoll buoyancy covers algae and `MeleeRecovery` covers exhaustion. |
| 2 | [Character selection and re-entry](../../backlog/done/direct-journey.md) — `GuestCharacterChoice` uses native Play for a one-run choice. A new run asks again, Continue restores and an idle guest can return. |
| 3 | [Markers](../../backlog/done/direct-gestures.md) — `LocationPingService` upgrades a second press to one urgent marker. `WorldMarkerGraphic` draws the ring, exclamation and direction until expiry. |
| 4 | [Command targets](../../backlog/done/direct-commands.md) — `CommandPlayerTargets` handles quoted names, duplicates, groups and explicit give targets. `WorldCommandCompletion` samples the issuer’s pointer. [World commands](../../backlog/done/world-commands.md) covers F3, F3+C and both edit planes. |
| 5 | [Direct identity](../../backlog/done/direct-identity.md) — `IpDirectIdentity` and `CheatPermissions` bind grants to a verified direct identity. Steam linking carries the character only. Name clashes require an ID. Cross-device checks include automated evidence. |
| 6 | [Submitting a command](../../backlog/done/direct-commands.md) — `ConsoleInputSession.SubmitOrClose` dispatches once, releases input and retains feedback and recall even on refusal. Unsent private drafts stay editable. |
| 7 | [Catalogue completion](../../backlog/done/direct-commands.md) — The seven-row viewport scrolls through every match. Keyboard and wheel reached wrench at index 301 of 302 in the December 25 pair. |
| 8 | [State delivery](../../backlog/done/direct-cadence.md) — `AdaptiveStreamCatalog` schedules directed edges independently. The configured ceiling defaults to 20 Hz (1–60). [Measurements](../direct-cadence-2026-12-20.md) cover both directions, four ceilings and two fluid loads. |
| 9 | [Console routing](../../backlog/done/direct-commands.md) — `NativeConsoleInput` and `NativeConsolePatches` cover the 48 fixed runtime names. Expansion from aliases, binds and repeat re-enters dispatch. Local utilities stay local. CUO enforces host, grant and target policy. |
| 10 | [Wounds and healing](../../backlog/done/direct-body.md) — `LimbBloodDisplay.Clear` clears residual blood on both views after a reset. Subsequent wounds still emit. The optional native heal flag preserves missing limbs. |
| 11 | [Riding and landing](../../backlog/done/direct-body.md) — `CarriedRiderPresenter` aligns the moving rider. `CarriedBodyReleasePolicy` handles incapacitation, death and disconnect. Voluntary release remains available and ordinary falls still hurt. |
| 12 | [Keypad](../../backlog/done/direct-encounters.md) — `KeypadPressed` carries the native pitch and clear cue. Each listener applies range and late join does not replay old keys. |
| 13 | [Held items](../../backlog/done/direct-body.md) — `RemoteItemSlot.Align` and `HeldItemDirectionPatch` use the correct hand, orientation and attachment when facing changes. |
| 14 | [Quick pickup](../../backlog/done/direct-gestures.md) — `LocationPingInputHandler` gives an eligible item first claim on middle click. UI and blocked actions preserve custody. Drag dwell and auto-open have separate handling. |
| 15 | [Merchant and corpse](../../backlog/done/direct-encounters.md) — Zero health keeps the merchant corpse visible until host removal. Persistence, removal and single-drop handling are covered separately. |
| 16 | [Turret](../../backlog/done/direct-encounters.md) — `CeilingTurretShot` and `TurretReplayTimeline` distinguish both attack sources, listener distance and off-screen attacks. |
| 17 | [Sonic attack](../../backlog/done/direct-encounters.md) — `SoundCannonCue` limits the charge by range. Release, miss and the hit on the local subject remain distinct. |
| 18 | [Layer 10](native-skiplayer-layer10-20261222-e.md) — `LayerArrival` uses standing clearance at depth 9. Both peers agree on terrain for fresh arrival and Continue without saved coordinates. |
| 19 | [Laboratory dialogue](../../backlog/done/direct-journey.md) — `LabStoryPatches` and `StoryPlayback` present the researcher and subject lines to their respective readers. |
| 20 | [Escape](../../backlog/done/direct-journey.md) — The shared escape advances lights and music. Each local view releases focus and restores movement. |
| 21 | [Chip routes](../../backlog/done/direct-journey.md) — `StoryParty` opens attacks for an unchipped player once the door wait ends. Both uniform and mixed parties are covered. [Mercenary ending](../../backlog/done/individual-mercenary-ending.md) follows each player’s held or worn scarf, ownership and rejoin. |
| 22 | [Story and ascent](../../backlog/done/direct-journey.md) — `RunEndingPlayback` and `StoryPlayback` limit movement locks to the relevant readers and resolve reader order, departures, spectators and return to play. |

## Other work in the batch
- [MP3 item sharing](../../backlog/done/player-music-sync-playback.md) passed the new `mp3-player` case on December 25. Two local clients used the native selector with a silent MP3. Playback differed by 10 ms after host selection, 3 ms after guest selection and 119 ms after rejoining.
- [Built-in IDs](../../backlog/done/namespaced-content-identifiers.md) now use `casualties_unknown` for items, blocks and the player selector.
  Both `world-commands` and `console-completion` passed on the December 25 build.
- [Custody](../../backlog/done/direct-custody.md) covers disappearing trees
  at boundaries and stable parent and child identities through two Continues.
- [Command feedback](../../backlog/done/direct-commands.md) now adds the issuer in the reply framework, including delayed, native and mod results.
  The original gamerule example missed the general requirement. Only camelCase rule names remain.
  The same ticket records the Java Edition inventory and selected additions. Foreground and
  background edits support region modes and masked copies. [World editing](../../backlog/done/world-commands.md) records persistence.
- [World speed](../../backlog/done/world-speed-control-permissions.md) and
  [sleep](../../backlog/done/player-stamina-recovery-and-sleep-wake.md)
  distinguish manual control, forced sleep, voluntary waking, dismissal
  and returning to the panel.
- [The bilingual window review](../../backlog/done/online-ui-ergonomics.md)
  checks seven pages, host and guest roles and returning to play.
  [Shared window rows](../../backlog/done/online-ui-view-classes-exceed-line-budget.md),
  [recipe availability](../../backlog/done/crafting-availability-frames.md)
  and [notices](../../backlog/done/hud-notices-over-native-panels.md) cover
  layout, changing materials and keeping native tasks readable.
- [Mod API](../../backlog/done/mod-api-foundation.md) defines host-owned
  world and per-item data. Mods send live updates separately. The
  [paired author guides](../../backlog/done/bilingual-mod-author-documentation.md)
  cover creation, building, validation, the sample shell and packaging.
  The API export contained 166 public types. The English and Chinese trees
  each have 47 pages and 66 example blocks after the log export update.

## Verification boundaries

The original IP logs show traffic before the change. Independent local
clients measured the revised schedule. Its feel on the original route
remains unknown. Captures cover the listed roles, languages and resolutions.
In-process input and background captures cannot verify OS focus or devices.
This record covers development builds. The cleanup kept the deciding
frames, reports and client logs and recycled the staged game copies,
superseded test runs and disposable build output.

## Findings from the full run

The host reached the laboratory and finished a personal route during
`character-solo-lock`. It stopped following its guest but remained in
spectator mode after returning to the menu. That mode suppressed local
sound across subsequent worlds. The host placed scrap and consumed the
material, yet neither client recorded the placement clip. The guest
still heard its own jump pad and machine sounds.

The [spectator lifecycle](../../design/mechanics/spectator.md) now
distinguishes leaving the world from stopping a follow or changing
layers. The check reads the camera and sound restrictions at the menu
before disconnecting. Placement also checks one clip on each client.

Other failures involved test setup and client lifetime. The suite now
uses the quick panel for backpacks, completes character choice on both
guest paths and removes the third client after its scenario. The
positionless save starts from a verified two-player backup. A synthetic
medical station cannot carry over to an unrelated recovery case.
The launcher handles planned host loss in managed runs. The first run
could not read the host log after the planned exit. The last host count
and the host total outside cases are therefore unavailable.

## Follow-up evidence

All three clients in `fixed` loaded build `b36d32e7f` with 367 verified
game adapter targets. The deployment check matched 54 files. The three
adapter files shared SHA-256
`9474FDD0C85BC718FD74A01A2065954D1A4717E8D2A1EAE81016D0F7D7FFF522`.

- The setting and world pages exposed their active rows. Host and guest
  completed the English and Chinese page tour. Speed controls respected
  all three permission levels. The guest could mark a favourite and sell
  items in trade, then jump with the layer panel open.
- The guest placed four clamps, extracted the cargo and attached both
  hoses in the laboratory. The device released the player. The host then
  entered spectator mode during a personal ending. At the menu, before
  leaving the room, the host reported no target, no spectator mode and
  an inactive sound gate. Both jump pad cases passed. Each client recorded
  exactly one `scrapmetal` callback for the same placement. This measures
  calls to the game audio path, not loudspeaker output.
- A third participant joined, exchanged private messages and disconnected.
  The host confirmed the departure. The following interrupted write recovered
  from backup with the two expected recovery errors. The cargo pod and all
  four machine scenarios passed.

The same run exposed an independent defect in three-player Continue.
After the first guest started loading, it received four repeat invitations
for the same new run. The later guest missed these repeats. Both received
five saved items on Continue, but the first still had a pending choice and
discarded the restore. The [character selection rules](../../design/game/character-selection.md)
describe the intended behavior for a refused invitation, loading and a
subsequent Continue.

The four scarf combinations, personal outcomes, mid-story reconnect,
Continue and returning to the laboratory passed. The remaining lab
observer could still occupy a valid seat, so the next wake and walking
checks inherited a non-playable character. The suite now treats that scene
as requiring a fresh playable world. The replacement host also needs the
same background window check used on initial launch. The host log rotates
on restart, so the outside-case host count after a restart only reflects
the log available to the driver at the end.

Two other fixtures needed game-specific corrections. The positionless
archive uses streams across the Unity JSON boundary. The acceptance input
now reaches the online hotkey reader for F6 before it looks for a teammate
backpack on the quick panel.

## Save and input regression results

In `recovery` the game copied an 8,805-byte layer-end archive, verified
that its source bytes stayed identical and restored both players at
depth 9. Both had supporting ground and clear standing colliders. The
terrain fingerprints matched. Two new runs still offered a character
choice. On three-player Continue, the three bandages kept swatches
3, 5 and 7 respectively. No player received another player's marker.

Both directions of blood draw reached 750 ml in the native bag and the
authoritative record. F6 opened the quick panel and selecting the backpack
closed it. After permission was revoked, the open inventory closed and
the panel no longer offered the action. Recovery and waking passed after
leaving the laboratory. The original launcher replaced its lost host,
verified background placement, restored the saved terrain and recovered
one matching item on the returning guest.

The guest's three jumps at the side of the pod rose less than one unit.
The host jumped through the central opening. In `pose`, an artificial
six-unit clearance requirement stopped the check before either jump.
For normal starting pods, the fixture now uses the opening at x = 0
from the game's placement code and keeps the observed floor height.
It checks readiness, sends the native jump input and measures each body.

In `stride`, both clients verified 367 targets. With the receiver's window
open, both owners walked, crouched, stood up and jumped on the first
input. From 489.615, the host reached 493.210 (remote 492.599), the guest
493.043 (remote 492.432). Each receiver's own body stayed within 0.5 unit
of its start. The two cases logged no warnings or errors. This run used
the same binaries as `pose` and the updated placement recipe in `3f7b75065`.

## Milestone checks

The latest results for all 133 cases passed across five runs. Focused runs
list only the cases they repeated. Times are in seconds. Setup includes
connecting. H and G count host and guest warnings/errors. Missing counts
appear as n/a. The full run's guest log includes 5,120 Unity sprite tiling
warnings.

### Full run

- Game `27388784`, artifact `0.1.0+290992148c558fee5202890426784a393c4abf54`.
- 2026-12-24 21:15:54 to 2026-12-24 22:48:08 UTC. Total 5534.0 s including shared setup 31.9 s.
- Passed 107 of 133. Omitted 0. Outside cases, H n/a and G 21/0.

| Case | Result | Setup | Action | Total | H | G |
|---|---|---:|---:|---:|---:|---:|
| world-fingerprint | PASS | 0.9 | 2.7 | 3.6 | 0/0 | 0/0 |
| starting-supplies | PASS | 0.9 | 2.7 | 3.5 | 0/0 | 0/0 |
| crafting | PASS | 0.9 | 4.0 | 4.9 | 1/0 | 0/0 |
| crafting-vessel | PASS | 0.2 | 34.3 | 34.5 | 5/0 | 1/0 |
| lockpick | PASS | 1.0 | 12.4 | 13.4 | 0/0 | 0/0 |
| medical-chart | PASS | 1.8 | 8.3 | 10.1 | 0/0 | 1/0 |
| medical-bandage | PASS | 2.9 | 7.7 | 10.6 | 0/0 | 0/0 |
| item-restings | PASS | 4.0 | 4.5 | 8.5 | 0/0 | 1/0 |
| item-customization | PASS | 1.7 | 3.8 | 5.5 | 0/0 | 0/0 |
| flare | PASS | 1.5 | 3.3 | 4.8 | 0/0 | 0/0 |
| crystal-shatter | PASS | 1.7 | 3.4 | 5.2 | 0/0 | 0/0 |
| give-item | PASS | 1.0 | 11.0 | 12.0 | 0/0 | 0/0 |
| direct-gestures | PASS | 2.8 | 29.3 | 32.1 | 3/0 | 0/0 |
| direct-cadence | PASS | 1.2 | 89.2 | 90.4 | 0/0 | 0/0 |
| world-commands | PASS | 37.0 | 59.3 | 96.3 | 4/0 | 4/0 |
| overlay-sound | PASS | 11.6 | 6.9 | 18.5 | 0/0 | 0/0 |
| settings-page | FAIL | 1.5 | 8.8 | 10.3 | 0/0 | 0/0 |
| online-window-review | PASS | 1.6 | 17.4 | 19.0 | 0/0 | 0/0 |
| console-completion | PASS | 1.5 | 16.1 | 17.6 | 0/0 | 0/0 |
| world-clock | FAIL | 2.0 | 6.9 | 8.9 | 0/0 | 0/0 |
| world-speed-permission | FAIL | 2.2 | 25.6 | 27.8 | 0/0 | 0/0 |
| pause-clock | PASS | 1.8 | 6.0 | 7.8 | 0/0 | 0/0 |
| clone-probe | PASS | 1.5 | 6.3 | 7.8 | 0/0 | 0/0 |
| spectator-presentation | PASS | 3.5 | 19.3 | 22.9 | 0/0 | 0/0 |
| trader | PASS | 3.5 | 5.3 | 8.8 | 0/0 | 0/0 |
| trader-backpack | PASS | 3.2 | 10.9 | 14.1 | 0/0 | 0/0 |
| remote-trade | FAIL | 2.7 | 44.9 | 47.6 | 0/0 | 0/0 |
| world-drink | PASS | 2.5 | 4.5 | 7.1 | 0/0 | 0/0 |
| layer-panel | FAIL | 1.0 | 11.1 | 12.1 | 0/0 | 0/0 |
| layer-arrival | PASS | 45.0 | 181.7 | 226.7 | 1031/0 | 1287/0 |
| layer-arrival-character-clearance | PASS | 0.3 | 119.7 | 120.0 | 1030/0 | 1030/0 |
| layer-arrival-replay | PASS | 0.2 | 131.2 | 131.3 | 1028/0 | 1033/0 |
| layer-arrival-positionless-continue | FAIL | 0.2 | 0.5 | 0.7 | 0/0 | 0/0 |
| retail-layer-5 | PASS | 15.4 | 86.4 | 101.8 | 6/0 | 3/0 |
| retail-layer-6 | PASS | 20.9 | 85.3 | 106.2 | 516/0 | 518/0 |
| retail-layer-8 | PASS | 27.3 | 106.0 | 133.3 | 9/0 | 7/0 |
| retail-layer-9 | PASS | 14.5 | 76.5 | 91.0 | 10/0 | 5/0 |
| retail-layer-9-desolate | PASS | 12.9 | 71.0 | 83.9 | 10/0 | 3/0 |
| world-census | PASS | 0.9 | 3.0 | 3.9 | 0/0 | 0/0 |
| craft-panel | PASS | 0.9 | 4.9 | 5.9 | 0/0 | 0/0 |
| craft-frames | PASS | 0.9 | 8.7 | 9.6 | 0/0 | 1/0 |
| notice-visibility | PASS | 1.4 | 7.4 | 8.9 | 0/0 | 0/0 |
| prosthetic | PASS | 1.1 | 5.0 | 6.1 | 0/0 | 3/0 |
| run-settings | PASS | 0.3 | 42.1 | 42.4 | 3/0 | 1/0 |
| extra-challenges | PASS | 25.0 | 64.4 | 89.4 | 4/0 | 4/0 |
| medical-dose | PASS | 0.9 | 9.4 | 10.4 | 0/0 | 0/0 |
| console-heal | PASS | 4.6 | 22.6 | 27.2 | 1/0 | 1/0 |
| eat-sound | PASS | 1.2 | 3.6 | 4.9 | 0/0 | 0/0 |
| flare-continue | PASS | 23.6 | 30.8 | 54.3 | 3/0 | 2/0 |
| save-continue | PASS | 23.0 | 41.5 | 64.4 | 5/0 | 4/0 |
| worlds-page | PASS | 1.1 | 5.8 | 6.8 | 0/0 | 0/0 |
| block-sync | PASS | 12.0 | 3.9 | 15.9 | 0/0 | 0/0 |
| world-fingerprint-after-mutation | PASS | 0.9 | 3.2 | 4.1 | 0/0 | 0/0 |
| block-idle-drift | PASS | 0.9 | 8.2 | 9.1 | 0/0 | 0/0 |
| block-reconcile | PASS | 1.1 | 6.2 | 7.2 | 0/0 | 0/0 |
| mine-blast | PASS | 0.9 | 9.1 | 10.1 | 0/0 | 0/0 |
| sawblade-contact | PASS | 0.2 | 38.6 | 38.8 | 4/0 | 1/0 |
| enemy-pairing | PASS | 1.2 | 4.7 | 6.0 | 0/0 | 0/0 |
| enemy-retained | PASS | 1.0 | 46.6 | 47.7 | 1/0 | 1/0 |
| enemy-kill | PASS | 27.0 | 3.8 | 30.8 | 0/0 | 0/0 |
| radiation-line | PASS | 1.3 | 4.4 | 5.7 | 0/0 | 0/0 |
| role-clearing | FAIL | 1.1 | 46.4 | 47.5 | 1/0 | 0/0 |
| host-after-continue | PASS | 22.8 | 60.6 | 83.4 | 2/0 | 3/0 |
| remote-removal | PASS | 5.6 | 5.9 | 11.5 | 0/0 | 0/0 |
| run-end | PASS | 50.2 | 7.7 | 57.9 | 1/0 | 0/0 |
| character-choice | PASS | 0.2 | 44.4 | 44.6 | 3/0 | 2/0 |
| new-member-continue | PASS | 0.2 | 75.2 | 75.4 | 4/0 | 2/0 |
| character-continue | PASS | 24.5 | 29.8 | 54.2 | 3/0 | 1/0 |
| native-slots | PASS | 22.1 | 64.4 | 86.4 | 9/0 | 4/0 |
| mounted-building | PASS | 23.4 | 63.0 | 86.4 | 8/0 | 3/0 |
| late-layer-switches | PASS | 25.4 | 2.9 | 28.2 | 5/0 | 6/0 |
| pod-team-wait | PASS | 1.0 | 25.8 | 26.8 | 1/0 | 2/0 |
| player-deaths | PASS | 1.5 | 48.6 | 50.1 | 1/0 | 2/0 |
| lab-chipped-host | PASS | 0.9 | 37.3 | 38.2 | 0/0 | 1/0 |
| lab-chipped-guest | PASS | 26.7 | 37.9 | 64.6 | 1/0 | 2/0 |
| lab-all-chipped | PASS | 26.0 | 35.6 | 61.5 | 5/0 | 6/0 |
| lab-all-unchipped | PASS | 26.1 | 39.8 | 65.9 | 5/0 | 6/0 |
| last-layer-gate | FAIL | 51.6 | 61.6 | 113.2 | 10/0 | 13/0 |
| character-solo-lock | PASS | 1.1 | 7.9 | 9.0 | 0/0 | 0/0 |
| medical-tourniquet | PASS | 25.9 | 11.4 | 37.2 | 6/0 | 3/0 |
| medical-splint | PASS | 4.7 | 8.9 | 13.6 | 4/0 | 2/0 |
| medical-injection | PASS | 4.7 | 22.9 | 27.6 | 3/0 | 0/0 |
| medical-peo | PASS | 0.2 | 41.4 | 41.6 | 5/0 | 2/0 |
| medical-blood-draw | FAIL | 1.7 | 17.4 | 19.1 | 0/0 | 0/0 |
| medical-cpr | PASS | 4.0 | 11.2 | 15.2 | 3/0 | 0/0 |
| medical-shrapnel | PASS | 3.5 | 12.1 | 15.6 | 1/0 | 0/0 |
| ground-glass | PASS | 4.1 | 6.5 | 10.7 | 0/0 | 0/0 |
| coil-contact | PASS | 3.8 | 34.4 | 38.2 | 0/0 | 0/0 |
| cactus-contact | PASS | 4.9 | 10.6 | 15.4 | 0/0 | 0/0 |
| medical-station | PASS | 4.0 | 8.5 | 12.5 | 0/0 | 0/0 |
| barbedwirefence-contact | PASS | 4.2 | 4.4 | 8.6 | 0/0 | 0/0 |
| jumppad-contact | FAIL | 4.0 | 8.9 | 12.9 | 0/0 | 0/0 |
| jumppad-object | FAIL | 4.3 | 11.6 | 15.9 | 0/0 | 0/0 |
| electric-crystal-contact | PASS | 2.5 | 8.3 | 10.8 | 0/0 | 0/0 |
| block-place-sound | FAIL | 4.3 | 13.6 | 17.9 | 0/0 | 0/0 |
| block-break-sound | PASS | 2.4 | 6.5 | 8.9 | 0/0 | 0/0 |
| give-container-sound | PASS | 1.1 | 9.7 | 10.8 | 0/0 | 0/0 |
| crafting-outcome | PASS | 4.1 | 4.4 | 8.5 | 0/0 | 0/0 |
| two-member-continue | FAIL | 2.8 | 57.1 | 59.9 | 0/0 | 0/0 |
| two-member-private-chat | FAIL | 1.4 | 53.9 | 55.4 | 0/0 | 0/0 |
| real-drag | PASS | 1.1 | 6.0 | 7.0 | 0/0 | 0/0 |
| late-join | PASS | 29.6 | 14.8 | 44.4 | 0/0 | 1/0 |
| sample-mod | PASS | 1.0 | 8.0 | 9.0 | 0/0 | 0/0 |
| drop-mid-transfer | PASS | 29.0 | 16.7 | 45.8 | 1/0 | 19/0 |
| save-write-interrupted | FAIL | 2.5 | 30.8 | 33.3 | 2/4 | 1/0 |
| save-continue-reentry | PASS | 142.4 | 64.2 | 206.6 | 3/0 | 2/0 |
| remote-backpack-refresh | PASS | 2.6 | 18.0 | 20.6 | 0/0 | 0/0 |
| remote-backpack-nested | FAIL | 3.8 | 33.6 | 37.4 | 0/0 | 0/0 |
| remote-liquid | PASS | 43.2 | 75.9 | 119.1 | 1/0 | 3/0 |
| retail-food | PASS | 3.7 | 17.8 | 21.5 | 0/0 | 0/0 |
| retail-inventory | PASS | 21.7 | 93.3 | 115.0 | 3/0 | 3/0 |
| remote-item-pair | PASS | 35.8 | 47.2 | 83.0 | 1/0 | 2/0 |
| remote-container-transfer | PASS | 3.0 | 20.0 | 23.0 | 6/0 | 5/0 |
| cargo-pod | FAIL | 2.9 | 24.1 | 27.0 | 256/0 | 258/0 |
| battery-charger | FAIL | 38.3 | 18.8 | 57.1 | 0/0 | 1/0 |
| battery-charger-gift | FAIL | 9.0 | 19.4 | 28.4 | 0/0 | 1/0 |
| scrap-eater | FAIL | 27.5 | 31.7 | 59.2 | 1/0 | 1/0 |
| machine-continue | FAIL | 1.6 | 31.6 | 33.2 | 0/0 | 0/0 |
| mercenary-route | PASS | 23.6 | 113.2 | 136.7 | 265/0 | 258/0 |
| ending | FAIL | 0.3 | 108.3 | 108.7 | 5/0 | 2/0 |
| ending-identities | FAIL | 0.2 | 158.4 | 158.6 | 6/0 | 2/0 |
| merc-lifecycle | FAIL | 1.6 | 3.5 | 5.1 | 0/0 | 0/0 |
| endless-heart | PASS | 1.1 | 73.0 | 74.1 | 782/0 | 769/0 |
| net-conditions | PASS | 6.7 | 72.8 | 79.5 | 3/0 | 1/0 |
| host-rule-toggles | PASS | 3.4 | 14.7 | 18.1 | 0/0 | 0/0 |
| player-recovery-and-wake | PASS | 3.3 | 46.7 | 50.0 | 0/0 | 0/0 |
| riding-hud-stop | PASS | 2.0 | 9.0 | 10.9 | 0/0 | 0/0 |
| shower-body-ownership | PASS | 0.2 | 126.2 | 126.4 | 4/0 | 2/0 |
| held-item-pose | PASS | 1.0 | 8.9 | 9.9 | 0/0 | 0/0 |
| direct-body-carry | PASS | 27.9 | 41.3 | 69.2 | 0/0 | 1/0 |
| body-pose-ownership | FAIL | 3.5 | 11.8 | 15.3 | 0/0 | 0/0 |
| direct-body-liquid | PASS | 1.0 | 7.6 | 8.6 | 0/0 | 0/0 |
| host-crash-restart | FAIL | 1.0 | 8.5 | 9.4 | n/a | 0/0 |

### Focused run (fixed)

- Game `27388784`, artifact `0.1.0+b36d32e7f9ea6829f9be16f7f44b52f9583bf3d1`.
- 2026-12-24 22:59:24 to 2026-12-24 23:27:30 UTC. Total 1685.3 s including shared setup 32.3 s.
- Passed 26 of 33. Omitted 100. Outside cases, H 0/0 and G 21/0.

| Case | Result | Setup | Action | Total | H | G |
|---|---|---:|---:|---:|---:|---:|
| settings-page | PASS | 1.0 | 7.1 | 8.1 | 0/0 | 0/0 |
| online-window-review | PASS | 0.8 | 11.4 | 12.2 | 0/0 | 0/0 |
| world-clock | PASS | 1.0 | 5.2 | 6.2 | 0/0 | 0/0 |
| world-speed-permission | PASS | 1.8 | 27.8 | 29.6 | 0/0 | 0/0 |
| spectator-presentation | PASS | 1.6 | 16.4 | 18.0 | 0/0 | 0/0 |
| remote-trade | PASS | 3.4 | 37.5 | 40.9 | 0/0 | 0/0 |
| layer-panel | PASS | 3.2 | 20.8 | 24.0 | 256/0 | 256/0 |
| layer-arrival-character-clearance | PASS | 0.2 | 115.8 | 116.0 | 1031/0 | 1027/0 |
| layer-arrival-positionless-continue | FAIL | 0.2 | 0.7 | 0.9 | 0/0 | 0/0 |
| worlds-page | PASS | 30.9 | 6.4 | 37.2 | 0/0 | 0/0 |
| role-clearing | PASS | 1.0 | 21.7 | 22.7 | 1/0 | 1/0 |
| last-layer-gate | PASS | 27.0 | 73.6 | 100.7 | 7/0 | 7/0 |
| character-solo-lock | PASS | 1.0 | 11.2 | 12.2 | 0/0 | 0/0 |
| medical-blood-draw | FAIL | 34.0 | 16.2 | 50.2 | 0/0 | 0/0 |
| medical-station | PASS | 3.4 | 7.6 | 11.0 | 0/0 | 0/0 |
| jumppad-contact | PASS | 1.2 | 38.9 | 40.1 | 0/0 | 0/0 |
| jumppad-object | PASS | 2.5 | 4.2 | 6.7 | 0/0 | 0/0 |
| block-place-sound | PASS | 2.5 | 5.7 | 8.1 | 0/0 | 0/0 |
| two-member-continue | FAIL | 2.7 | 112.3 | 115.0 | 4/0 | 0/0 |
| two-member-private-chat | PASS | 24.1 | 57.5 | 81.6 | 0/0 | 22/0 |
| save-write-interrupted | PASS | 0.9 | 27.6 | 28.5 | 1/2 | 2/0 |
| remote-backpack-nested | FAIL | 1.0 | 16.3 | 17.3 | 0/0 | 0/0 |
| cargo-pod | PASS | 17.5 | 67.4 | 84.8 | 260/0 | 263/0 |
| battery-charger | PASS | 48.1 | 27.6 | 75.7 | 2/0 | 2/0 |
| battery-charger-gift | PASS | 25.8 | 31.6 | 57.4 | 8/0 | 8/0 |
| scrap-eater | PASS | 71.5 | 52.1 | 123.6 | 5/0 | 2/0 |
| machine-continue | PASS | 23.7 | 49.4 | 73.1 | 3/0 | 3/0 |
| ending | PASS | 24.3 | 99.4 | 123.7 | 14/0 | 6/0 |
| ending-identities | PASS | 30.6 | 96.0 | 126.6 | 10/0 | 8/0 |
| merc-lifecycle | PASS | 44.3 | 76.5 | 120.8 | 6/0 | 4/0 |
| player-recovery-and-wake | FAIL | 1.6 | 22.7 | 24.4 | 0/0 | 0/0 |
| body-pose-ownership | FAIL | 1.2 | 11.0 | 12.2 | 0/0 | 0/0 |
| host-crash-restart | FAIL | 1.1 | 12.8 | 13.9 | 1/0 | 0/0 |

### Focused run (recovery)

- Game `27388784`, artifact `0.1.0+7405a49b1e06e5ce317aa5896a199c572b6d48d5`.
- 2026-12-24 23:34:11 to 2026-12-24 23:44:26 UTC. Total 615.0 s including shared setup 3.1 s.
- Passed 8 of 9. Omitted 124. Outside cases, H 0/0 and G 3/0.

| Case | Result | Setup | Action | Total | H | G |
|---|---|---:|---:|---:|---:|---:|
| layer-arrival-positionless-continue | PASS | 0.1 | 131.0 | 131.2 | 1287/0 | 1286/0 |
| character-choice | PASS | 0.2 | 42.1 | 42.3 | 3/0 | 2/0 |
| medical-blood-draw | PASS | 0.9 | 17.9 | 18.9 | 1/0 | 0/0 |
| two-member-continue | PASS | 3.0 | 65.7 | 68.7 | 2/0 | 2/0 |
| remote-backpack-nested | PASS | 0.9 | 65.0 | 65.9 | 0/0 | 1/0 |
| merc-lifecycle | PASS | 21.2 | 75.7 | 96.9 | 5/0 | 4/0 |
| player-recovery-and-wake | PASS | 1.7 | 76.6 | 78.3 | 1/0 | 0/0 |
| body-pose-ownership | FAIL | 1.5 | 28.0 | 29.5 | 0/0 | 0/0 |
| host-crash-restart | PASS | 24.3 | 49.5 | 73.8 | 3/0 | 1/0 |

### Focused run (pose)

- Game `27388784`, artifact `0.1.0+eb6678331c9715136fb350276209146284b3c042`.
- 2026-12-24 23:49:39 to 2026-12-24 23:50:53 UTC. Total 73.9 s including shared setup 29.4 s.
- Passed 1 of 2. Omitted 131. Outside cases, H 1/0 and G 2/0.

| Case | Result | Setup | Action | Total | H | G |
|---|---|---:|---:|---:|---:|---:|
| player-recovery-and-wake | PASS | 1.0 | 32.3 | 33.4 | 0/0 | 0/0 |
| body-pose-ownership | FAIL | 1.1 | 7.9 | 9.0 | 0/0 | 0/0 |

### Focused run (stride)

- Game `27388784`, artifact `0.1.0+eb6678331c9715136fb350276209146284b3c042`.
- 2026-12-24 23:55:19 to 2026-12-24 23:56:39 UTC. Total 79.9 s including shared setup 28.8 s.
- Passed 2 of 2. Omitted 131. Outside cases, H 1/0 and G 2/0.

| Case | Result | Setup | Action | Total | H | G |
|---|---|---:|---:|---:|---:|---:|
| player-recovery-and-wake | PASS | 0.9 | 30.8 | 31.8 | 0/0 | 0/0 |
| body-pose-ownership | PASS | 1.1 | 16.9 | 18.0 | 0/0 | 0/0 |
