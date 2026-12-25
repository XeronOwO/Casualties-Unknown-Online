# Verification and Evidence

This page starts the evidence chain for the current architecture. Key mechanisms
should be traceable to a source path, a test, or a self-check fact sheet.

The [December 20 playtest record](acceptance/private-playtest-20261220.md) links all 22 original reports and additions to the December 25 scope review. All 133 original local scenarios passed across builds. The command corrections used two targeted paired scenarios. The revised `mp3-player` case passed with ordinary Play, two independent devices and a mid-song rejoin. `console-completion` passed. The original IP connection was not retested.

## Current baseline

| Item | Value |
|---|---|
| Test suite | **8,253 main tests and 924 normative gates passed** after [the command corrections](../backlog/done/direct-commands.md) and [nearby MP3 playback](../backlog/done/player-music-sync-playback.md). See the [December 18 private playtest](acceptance/private-playtest-20261218.md) for the tested ZIPs and coverage limits, the [December 17 controls](acceptance/private-playtest-20261217.md) for earlier reproductions and [test timing](test-parallelization.md) for feedback tiers. |
| Test feedback tiers | The `Integration` trait marks full-stack, game-assembly and socket tests. `TestClassSizeGateTests` caps a class at 40 xUnit cases or data rows. |
| Build | The December 25 Debug solution build passed with zero warnings and errors. The last recorded Release build was `afc21f86d`. |
| Format | Whole-solution `dotnet format --verify-no-changes --no-restore` passed on December 25 with zero changes. The tool still reports a workspace load warning. |
| Architecture | `SourceShapeGateTests.Architecture_OneTopLevelTypePerFileAndAggregateLimits` passes, including the former Phase E guard ports |
| Event and entity checks | `RepositoryGateTests` covers event replay and entity event dispatch |

The [release adaptation audit](../development/release-baseline-audit.md) records the installation hash and coverage limits. See the [two- and three-client IP results](../backlog/done/1.0-regression-sweep.md#steam-build-27388784) for Steam build `27388784` and [native opening settings and command overlay scale](acceptance/native-start-and-console-scale-20261212.md) for the December 12 repair ZIP.

The [IP-direct grant and whitelist check](acceptance/ip-direct-cheat-grant-20261224.md) verified the Admin actions and reconnect on December 24. See [IP identity and grants](../backlog/done/direct-identity.md) for Steam and cross-transport coverage.

### Deferred world objects on Continue

`native-building-death-core-20261130-01` used game `26666273` and CUO
`0.1.0+cdfff0b0ad8594d5f0e388c5e64a8a714729299c`. Twelve of thirteen cases passed in
294.8 s through cleanup. In `player-deaths`, both players saw the guest's death count
rise from zero to one and stay at one after Continue. The guest received a world
entry snapshot in the menu, materialized the incoming trap layout and a runtime
`containercrate`, and reported 179 `NullReferenceException` errors in `BuildingEntity.Update`
before the native world loaded. The acceptance case correctly failed.

`native-runtime-entity-entry-20261130-01` used the same game and CUO
`0.1.0+7e42e390b35b99b72e4b7ac8584593511e20b165`. It passed `save-continue`,
`mine-blast`, `player-deaths`, `two-member-continue` and `late-join` in 229.9 s
through cleanup. In `player-deaths`, the guest received `WorldJoin` at 07:12:22.164,
logged its live terrain at 07:12:30.360, then materialized the crate from the
preceding mine blast at 07:12:31.633. The matching trap layout applied before the
115 geyser liquid types. All five cases reported zero client errors. The host's
two remote clones also recovered the color-5 and color-7 bandages after the
three-player Continue. The three boxed games exited and desktop settings matched.

### Two geysers in the same grid cell

`release-milestone-20261130-05` began with 106 geysers on both clients at game
`26666273`, CUO `0.1.0+7e42e390b35b99b72e4b7ac8584593511e20b165`. At 07:15:39 the
host scanned 250 trap entries and sent its periodic repair. The guest destroyed
two geysers at approximately `(−353.5,85.6)` and `(254.8,−46.4)`. `world-census`
then reported 106 host geysers and 104 guest geysers. At both locations two
stock spouts were less than one unit apart and shared the same integer grid cell.

The trap-layout registry used to collapse those entries by kind and cell. It
now keeps separate positions and still folds repeat reports of the same prefab
at the same point. Both regression inputs reproduced an unwanted local destroy
after a simulated in-session repair on the former code. Both now survive the
same transfer and alignment. The snapshot format remains the same.

### Immediate invite followed by a manual leave
In the same milestone the guest activated its new IP session at 07:26:31.583.
The host's entry arrived before a frame sampled that guest in the idle menu.
The guest finished entry and played, but the join recovery window stayed armed.
When `drop-mid-transfer` left for the menu at 07:27:12.386, the old window sent a
re-entry request and the guest began loading again before disconnecting. The
subsequent IP handshake recovered the three-item body record, but the guest's
overlapping scene transition left it in the menu. The following interrupted-save
case could not repair that session and never reached its own archive assertion.

The join-armed window records that the guest is already out of the world when it opens; the regression delivers an invite before the first pump and verifies successful entry closes recovery, with no ask on a later manual leave. The host-pull window still waits for the guest's earlier world unload.
### Native tutorial refusal and run entry
On retail game `26666273`, isolated IP host checks with `didbasiccourse=0` left the native menu open with its tutorial warning and no scene load. Release `a371e7f68` nevertheless changed run ID 0→2 in both checks: Start allocated a world directory, and Continue restored archive revision 1278 (426 world item rows, two saved characters) and armed invitations. Release `0.1.0+832e5f1d8f5ffc8947bc00e4df599e735504c47b` (41 DLLs, ZIP SHA-256 `AA78CB1148FFBF55D16F12FD7A55720B2397EBF2348C83ED2F87D23D2503522F`, 7,714 automated tests) kept run ID 0 and left the scratch archive files unchanged in both refusals. Calling Start twice, then Tutorial and Continue in the same loading frame with the tutorial gate unlocked, reached the world with run ID 2 and one archive. A locked IP guest likewise stayed in the native menu with the warning. Its CUO phase was `Starting` on `a371e7f68` and `Idle` on `832e5f1d8`; after unlocking the test fixture and explicitly rejoining, the guest entered the same run 2 as the host. On the same repaired build, the isolated IP host saved a fresh world with `/save`, left to the menu and continued the same-content revision 611. The live restore accepted all reported world facts, 77/77 enemies and 274 world-item entries, with zero logged errors. A separate archive from a different content set entered the world but refused one recipe row. The locked-course failure does not explain the earlier intermittent menu return on an unlocked guest.
### Ordinary drill pod position and repair
On retail game `26666273`, isolated IP Release `0.1.0+832e5f1d8f5ffc8947bc00e4df599e735504c47b` used staged copies of the ordinary native pod, the native repair call with a real kit, and the native crouch binding. Repair worked and consumed the kit only on the repairer's client, whether host or guest; the matching staged pod on the other client stayed non-working. Natural spawn, late join and Continue were not covered. In the outside control, the host was 1.2 units from the pod horizontally and the guest was 8 units away: the host named the guest as missing and both stayed on layer 0. In the opposite-edge checks, both were 1.2 units horizontally and 0.5 units vertically from the pod; the host's remote-body read agreed. With either rider the host counted only 1 of 2 at the pod and both remained on layer 0; the guest also received the refusal. The 2.4-unit body-to-body gap explains the refusal when the coordinator centers the original 1.5-unit check on the rider rather than the pod. These are pre-fix observations.
Release `0.1.0+735ce0addbbb7e67d7ff864c241bf8d936679422` (41 DLLs, ZIP SHA-256 `893DE3EEF6DBE451C40F79377F014F87E93CB76543584C9654B61E642AC27D53`) was checked on the same retail build. The registered `pod-team-wait` passed in 24.7 s including its shared-pair setup: the host's native crouch was refused with the other player 8 units away, both stayed on layer 0, and the same repaired pod reset its latch and accepted both players at opposite 1.2-unit edges. Both settled on layer 2. A separate guest-triggered run observed the matching refusal, the same-pod reset and the same 0→2 retry with the host at the opposite edge. Both runs had zero logged client errors and all seven isolation checks passed. Automated checks cover a refusal for a stale or unstamped attempt and confirmation only to the winning rider; these runs do not measure the native arrival effects under simultaneous starts. Repair sharing was not changed. The same build also passed the registered `cargo-pod` regression in 39.9 s including shared-pair setup: outside refusal, exactly one 9→10 advance, and cargo owned only by the carrier after Continue and after IP reconnect; zero logged client errors and all seven isolation checks passed. Its first attempt reached Continue but the reconnect fixture used the wrong port. Full automated checks: 6,879 behavior tests and 843 normative gates.
On the same retail build, `735ce0add` also reproduced the local-only repair on a naturally generated layer-0 pod, despite 25/25 bit-exact paired mounts before and after same-layer Continue. Release `0.1.0+1399ccd3cdaed92dc96b6705d5fffb552e3a05a0` (41 DLLs, ZIP SHA-256 `C01E606F8653088AF0F325E619656CE05BA215863D9BAE71E7544A4DC5DB96E1`) passed two isolated IP runs. The guest paid in one and the host in the other, through the native `DrillPod.OnUse`. Both copies of the selected natural pod became working, lost their use target, and displayed the repaired description. Only the payer lost a kit. After `/save`, return to menu, same-layer Continue and peer rejoin, the fresh and continued mount censuses were 25/25 and 24/24 in the respective runs. Both restored the exact selected repair and kept only the unpaid kit. Zero client errors and all seven isolation checks passed in both runs. Tests cover duplicate payment, current rather than former ownership, and stale character snapshots. The same Release passed the registered `pod-team-wait` regression in 25.8 s including shared-pair setup: a runtime-spawned pod repaired through native OnUse still refused the outside rider and took both clients from layer 0 to 2 after the same-pod retry, with zero client errors. A separate third participant joining for the first time, simultaneous payment in-game, and repair in a higher layer were not exercised. Full automated checks: 6,885 behavior tests and 843 normative gates.
### Remote medical admission on retail 1.0.2
On game `26666273`, the `1399ccd3c` isolated IP baseline compared native self-use with the actual remote wound-view release on limb 4. An organic dislocation did not open the makeshift wrench's native minigame, but the remote operator opened it. A low-infection organic forearm opened the native amputation minigame; a protected limb did not. Cutting a fitted forearm prosthesis at infection 0 removed it at once without a minigame. Remote requests for the organic forearm and the fitted forearm were both refused as not infected enough; the patient's prosthesis stayed attached. Release `0.1.0+f09eb357c8bc761448978daad90b6729765cdda5` (41 DLLs, ZIP SHA-256 `B6D1F000DD2CA1EF4D7509F518EDD43B77B193879AC2BD98BE18EBB24BB15BB8`) no longer sent an organic makeshift-wrench operation from that gesture or opened its minigame. The standard wrench on the organic joint and the makeshift wrench on the fitted joint still opened it and were accepted by the host. An automated stale-snapshot control used the opposite prosthesis state in the host's copy; the patient's live state decided both ways. Zero client errors and all seven isolation checks passed in the baseline and repaired runs. Full automated checks: 6,888 behavior tests and 843 normative gates. These are admission checks, not completed treatments or a fix for the amputation paths.
In an isolated completion check on `f09eb357c`, raising the patient's forearm infection to 90 cleared the legacy gate. The operator's native minigame reached progress 1 and the patient's forearm was removed. The operator's own forearm stayed present, but finishing on the display body emitted one operator-owned limb-latch event for that limb. Release `0.1.0+c48bd5ff80fd6876a09c08e3b4a5a19170480f55` (41 DLLs, ZIP SHA-256 `DC573722E0F5BA589CB766C32E8DBAC0F3FF6B095089DE0A70A7D4C959CE1CFD`) repeated the result on the patient without that display-body report. Cutting the operator's own fitted forearm subsequently produced one legitimate latch and no minigame. Both runs used native minigame physics and update with staged hand position and velocity, not an assigned progress value. Zero client errors, seven isolation checks passed, and the Release passed 6,888 behavior tests and 843 normative gates. This change only fixes ownership of the report; the legacy remote admission, native effects and settlement still need work.
Using the same high-infection forearm control in isolated IP, two native saw runs crossed 0.9994→1.00017 and closed the operator's minigame. On `c48bd5ff8` the host logged completion at 0.999 and the patient's forearm remained: the final 0.00077 step was below the live batching threshold. Release `0.1.0+510700dee0e237d31ded2a753ee24bf16ebabc78` (41 DLLs, ZIP SHA-256 `12F9AA075219EF5172F182E10A30B0B855BFF16031ECC9CC387DBC55D892A6A4`) sent the native terminal total and the host completed at 1.000; only the patient's forearm was removed. Both runs logged zero errors and passed all seven isolation checks. The session test covers partial treatment and end-request top-up after a 0.9994 live update. Full automated checks: 6,888 behavior tests and 843 normative gates. This fixes the lost terminal cut, not the infection gate, instantaneous prosthesis removal, or patient-side native progression.
Release `0.1.0+1da864952ab8ab69e25f2ea9d6d8d04d5de15693` (41 DLLs, ZIP SHA-256 `0701BA90F22F9829F45111F07092907661270DE01BF924DB137EAC4F88138857`) passed the actual remote wound release with a machete and a guest's fitted forearm at infection 0. No saw opened; the patient lost the prosthesis and the operator's forearm stayed attached. The host stored the patient's native result and completed at 1.000. On the surviving upper arm native self-use changed skin 100→80, muscle 100→92.5, bleed 23→0 and pain 0→25 immediately; the delayed remote read was skin 80.25, muscle 92.87, bleed 0 and pain 21.14 after native updates. A separate run on the same artifact repeated the high-infection organic saw regression, including the final sub-threshold step, and only the patient lost the forearm. Both runs had zero logged errors and passed seven isolation checks. Full checks: 6,894 behavior tests and 843 gates. Guest-as-operator, drops, reconnect and a third observer were not exercised here; the remote organic infection gate and native settlement remain open.
Release `0.1.0+de5976666bbb7613bf770e773df46d9782df4e71` (41 DLLs, ZIP SHA-256 `7AF56DF186A70DC8A23CEF615072D90E5C88D0221D8F9F98F25B87396A3968D1`) on the same retail build passed the actual remote release against a zero-infection upper arm and refused the abdomen. The native saw crossed 0.9994→1.00017. Only the patient lost segments 3/4/5; the original hand item dropped. After staged stabilization and INT 14, the patient fitted `peo` using the native chest target. Same-layer Continue restored all three segments fitted and did not return the device. Dropping six incoming limb frames left one payment; replay cleared the pending result. A deliberately incomplete offer restored the absent branch without a second native dismember and returned the same device ID with zero payments. In two separate runs the owned guest process exited before seeing a fit answer: when the host had received no offer, same-run rejoin recovered the absent branch and exactly one original device; when the host had committed, it recovered all three fitted segments and zero devices. The same artifact also passed the immediate fitted-prosthesis removal and native self-cut controls. All six runs had two client logs, zero errors and seven isolation checks. Full checks: 6,904 behavior tests and 843 gates. These runs do not cover remote leg/distal cuts, a third observer, Steam, or unattended post-cut recovery.
### Loaded flesh rebuilder
On game `26666273`, two isolated IP runs on the `1da864952` Release above used the actual remote wound-view release over the patient's head. The operator's held `minifleshrebuilder` had three native-loaded `experimentflesh` ingredients. Before release, the second run directly read three distinct child IDs in the patient's received inventory data but zero native children on that same tool's standing copy. The patient-side log reported running the delegate; the face stayed disfigured, all three ingredients remained on the operator at condition 0.9958, and the tool stayed at 1.0. Native self-use of the same tool on the same staged face condition cleared disfigurement and removed all three ingredients while leaving the tool at 1.0. Both runs recorded zero client errors and all seven isolation checks passed. This reproduces a loaded-tool defect, not a drop or an unregistered supply. Other injury branches, roles, and persistence were not tested.
On the same game, isolated IP Release `0.1.0+497723e8d8ccc5b57ff87381b172207b1e967e65` (41 DLLs, ZIP SHA-256 `1B1ECC9E29C081211BB6DC5181AA6D519DC8F1DD01B926EA20E906022A39A552`) passed the actual remote head release in both directions: host paid three distinct stock ingredients and guest paid four; the patient lost disfigurement and the payer kept the empty tool. Two ingredients and release over the chest left the face unchanged and kept the exact load. Same-layer Continue restored the repaired face on a new body and the original empty tool at condition 1. With 69 incoming kernel frames suppressed, the host had spent the load while the live patient still showed the wound; checkpoint revision 645 with no journal tail then repaired the same body. In a separate run, the disposable patient process exited with 78 frames dropped and rejoined the same run with the repaired face and no refund. All six runs passed seven isolation checks and recorded only the four expected offline Steam startup errors per pair. Full checks: 6,947 behavior tests and 843 normative gates. Stale custody and duplicate settlement are automated controls; eyes, tissue, payer-side checkpoint recovery and Steam were not exercised in these live runs.
### Each living player implants cargo before departure
On retail game `26666273`, a non-endless IP control on `1da864952` used the generated Blue Heart and native animation: the guest's abdomen reached skin 20.0072 and pain 79.3467; the host had no cargo and its own Heart had not started. Both stood at the same cargo pod and the guest's native use still took them 9→10. Release `0.1.0+1ffd38b73da4b9af82fcf4e22a016c32fe5cf723` (41 DLLs, ZIP SHA-256 `A45093C57F10F71C1F9EC581A447770D8E73443ABCC4E5C3C3637DE21FA0FC0B`) passed the registered `cargo-pod` on the same game (96.1 s wall): the guest's native use refused an out-of-range living host, then refused the unimplanted host inside the same range. Each played its own native animation (abdomen skin 100→about 20; pain 0→about 80); repeated use then produced one shared 9→10. Both kept their own visible cargo in the same bodies, and both restored it in new bodies after Continue. The guest still had it after IP rejoin with no carried items.
A second run on that Release joined the guest for the first time after the host reached depth 9. The owned guest process was killed while locked in its native animation; the host still stored the guest without cargo. The restarted client rejoined the same run, began a new native animation without cargo, and completed it. Same-layer Continue then restored only the guest's implant. Approaching the regenerated Heart for 7.05 s neither restarted the animation nor repeated injury: skin rose 20.75→21.25 and pain subsided 6.60→0.01. The unimplanted host could still finish its own Heart, and the pair descended once. The ordinary `pod-team-wait` regression passed in 30.2 s wall with its unchanged native repair and crouch. All three runs had zero client errors and all seven isolation checks passed; `cargo-pod` recorded 277 host and 290 guest warnings. Full automatic checks: 6,896 behavior tests and 843 normative gates. These are dual-client IP readings, not Steam, multiplayer beyond a pair, or a save cut before the host receives a completed implant report.
### Follow-up selected cases
On game `26666273`, `f1c520f10` passed world census after the first periodic repair (1,885 on each client), death counter, three-player Continue and late join. In the lab the native left binding took both bodies from X 54 to X 16.878 (host) and X 16.137 (guest). The scientist's native cutscene cleared the attack restriction; dialogue timing and attack staging remain in the fixture. The `ad4f2ebe7` run passed the lost-acknowledgement transfer in 19.6 s and the deliberately interrupted archive in 14.7 s. The fixture waits for the granted item in the host's view of the member's backpack and clears the packet filter even after failure. Both surface endings and the guest's local Biopod outcome passed in 57.8 s; the fixture stages the exit pose on the native condition-check frame.

The same run carried cargo through descent, Continue and IP reconnect. Its cargo
case failed on 180 host and 235 guest `EndLabScript.Update` exceptions. That
selection reused the lab from `last-layer-gate` and wrote depth 8 into the
same scene for the cargo approach. The layer setup now takes a real menu
transition when the lab remains loaded. The numbered layer write refuses to
run against a loaded lab.

`lab-cargo-ending-20261130-01` used game `26666273` and CUO
`0.1.0+250debe77cc1bb705b9df6ef23e9f628c4dccc08`. The lab, cargo and ending
cases passed consecutively in 194.6 s through cleanup with zero client errors.
After taking the menu transition out of the lab, both players reached depth 10
in the same bodies. The guest's cargo remained visible after Continue and IP
reconnect. Both surface branches and the guest's local Biopod result passed.

`host-crash-candidate-20261130-06` used the same game and CUO builds with a
desktop host and one boxed guest. The replacement host read the live archive at
revision 429, reopened the session, and the guest recovered exactly one marker
with its original instance ID `9092323581`. The case took 57.1 s and the run
took 90.6 s through cleanup. The managed clients exited and desktop settings matched.

The Release archive for `250debe77` contains 41 entries, including both Steam
runtime libraries and the install note. Its SHA-256 is
`258508841EC9D79BAAE1CA8E6534007904EA8AB77E95E2585EDEA06F1C318DDA`.
The archive has no acceptance driver assembly.

### A dead guest when the host ends the run

During `release-milestone-20261130-06` on `250debe77`, the guest's death receipt
was visible at 08:06:35.742. The host's run-end message arrived at 08:06:35.827.
The queued menu load reached `PlayerCamera.ToMainMenu` and the receipt hook
entered spectator mode at 08:06:35.829. The death counter had incremented on
both clients, but the guest stayed in the ended world and Continue could not
proceed. The receipt hook now gives recorded departures back to the menu load.
The death regression reads the actual receipt before the host leaves.

The next case reached both live lab scenes, but an open console on the host
kept native movement input from reaching the body. The walk setup now
closes an inherited console and verifies the state before pressing left.

`death-receipt-core-20261130-01` on `25e41ed55` passed 11 of 12 cases in
277.9 s through cleanup. The guest showed the death receipt before the host
left, stayed subscribed in the menu, and entered the continued world on the
same connection. Both sides read one recorded death. The lab case reached
depth 11, but the host could not walk. Its log showed the surface cutscene
starting at depth 10 between the fixture's layer write and descent calls.
The new dispatch sets the preceding depth and starts native regeneration
in the same game frame, so the interim depth cannot start an ending.

### A surviving guest's saved character during descent

`death-lab-ending-20261130-01` on `b2b88a3e5` passed late join, cargo descent
and both surface branches. The lab no longer started the unintended surface
ending. A different failure occurred at 08:28:16.336, when the host sent a
saved character while the guest was already following the descent. The run
coordinator had temporarily stopped reporting the guest body. The character
receiver queued the restore and applied the old coordinates `(0,450)` at
08:28:16.824, after the lab generated. It only refused the later duplicate.

The character receiver now checks the native body's identity on arrival and
refuses every ordinary handback for a body that survived descent. The same
policy allows explicit respawn and genuine re-entry on a new body. This run
also exposed an independent fixture issue. Fatal brain damage at normal speed
left consciousness initially at 99.96 and the guest missed the death-receipt
deadline. The fixture stages unconsciousness together with fatal injury and
still requires the native camera to produce the receipt.

`preserved-descent-candidate-20261130-01` used game `26666273` and CUO
`0.1.0+62cd3e81099c59d0145673acbecb910b8111064b`. All 14 selected cases
passed in 344.0 s through cleanup, with no errors from either client. The
guest displayed the death receipt at consciousness 0 and returned through
Continue with the same session and one recorded death. The guest refused
both saved-character handbacks during the laboratory descent. Host and guest
spawned near `(54,-10)` and used the left binding to reach X 16.648 and
16.979. The scientist's native gate cleared on both clients. Cargo descent,
late join, both surface branches and the guest's local Biopod also passed.
The two boxed games exited and the desktop display settings matched.

### November 30 release candidate

`release-milestone-20261130-07` passed 68/69 cases on game `26666273` and CUO `776013bd3` in 1,171.9 s.
The desktop host recovered one copy of guest marker `516031520337` after a crash. The two archive
errors were from `save-write-interrupted`. There were no outside-case errors.

The container handoff failed when the fixture placed the guest 16.76 units from the drop on the cave roof.
The fixture now positions the pair before staging the native drop and checks reach. On the same build
with fixture `6b0459c43`, `container-give-candidate-20261130-02` passed five cases in 69.1 s with zero errors.
The guest's trash bag `80354689858` held bandage `1511828488193` and the guest recorder captured `backpack2`.

The 41-entry Release ZIP for `776013bd3` has SHA-256 `6C9570CEC3B3F4A5445AABE806BB928D2AC8FA9A6967CCB05843DD8FB52436F3`.

### December 1 milestone follow-up

`release-milestone-20261201-02` passed 61/69 on game `26666273` and CUO `482c64890` in 1,175.7 s. The boxed host restored the crash marker and logged two offline Steam startup errors.
The alternate client exited during `two-member-continue`. Wrapping a limb at 1 skin health produced no lasting reduction in bleeding.
On `794fb72f3`, three focused cases including the empty-inventory reconnect passed. [Cargo and sample mod evidence](../backlog/done/1.0-cargo-pod-advances-a-guest-alone.md#empty-inventory-on-ip-reconnect).
`core-candidate-20261201-01` on `1dae6011f` passed all nine cases in 177.9 s through cleanup with zero errors.
Its smaller native hit left 63.7 skin health, and the wrap reduced bleeding from 2.335 to 2.059.

On `794fb72f3` with fixture `2d88099e2`, `milestone-fixtures-fixed-02` passed three cases in 103.2 s through cleanup with zero client errors.
The English Worlds page showed one save point and a retention of ten. After initial alignment the radiation lines fell 2.48 and 2.77 units.
The guest gripped cargo at hand x = −516.6 and finished extraction, hoses and door unlock. On `1dae6011f`, `milestone-desktop-recovery-repeat-03` passed three-player Continue and host crash restart using IP direct.

`release-milestone-20261201-03` covered all 69 cases on `1dae6011f` with a Steam-initialized desktop host and two boxed guests. It passed 67 in 1,235.0 s through cleanup.
The managed clients exited and native saves, settings and desktop display preferences matched. Cargo reconnect, the sample mod, bandaging, Worlds, radiation and both recovery cases passed.
After ordinary descent, the building census found six differing groups with the same initial generation stream. One lab drag reached cargo x = 976.3, below the native 980 threshold.
`world-placement-witness-20261201-02` verified the revised drag after player death and layer re-entry. The staged input gripped at x = −508.2 and pulled the cargo to x = 993.1. The guest fitted both hoses and unlocked its door.
`world-placement-candidate-20261201-01` on `df7dd2aeb` passed five cases in 173.4 s, including the original failing layer baseline and re-entry. [Stock building evidence](../backlog/done/1.0-stock-buildings-diverge-after-descent.md).
`core-candidate-20261201-02` passed 9/9 in 179.4 s. On the same build, `progression-candidate-20261201-01` passed five cases in 233.8 s, including the lab, ending and endless reset. All three runs preserved native saves, settings and desktop preferences.

### Laboratory operation through game input

`lab-operation-input-20261130-03` used `776013bd3` with the panel cleanup
in fixture `2b687bfcc`. The last-layer gate passed in 39.3 s. The guest's
native escape coroutine entered the surgery room after the fixture placed
the body at its entrance. Preparation also staged the anesthesia timer.
The guest walked from X 287 to 304.52 with its movement binding and used the
device with the native interact binding. Pointer aim and attack drags opened
all four clamps. The guest kept the same body throughout those steps.

In `lab-cargo-raycast-ab-20261130-02` on the same build, a cargo drag lost its
hold at local X 235.3. The ordered UI hits were `Torso`, `Cargo`, then
`MinigameScreen`. Temporarily disabling only the torso artwork's raycast
during extraction let the same guest complete surgery while the host stayed
on its own branch. The adapter patch in `38fab2c7d` removes the artwork hit
from the native minigame's current hit list only when it immediately covers
the cargo during extraction.

`lab-surgery-candidate-20261130-04` verified that deployed Debug artifact
on game build `26666273` with the camera and panel checks in fixture
`f2405ffc5`. All three cases passed, with zero client errors.
`last-layer-gate` took 47.5 s. The guest walked to the device, interacted,
opened four clamps, extracted cargo to local X 991.0, attached both hoses and
unlocked the door on its original body. The host kept its body, stayed out of
the escape branch and had a locked surgery door. The fixture staged cargo,
escape entrance and anesthesia before the input sequence. Total wall time
through cleanup was 112.2 s. Both clients exited and the desktop display
preferences matched afterward.

### December 5 release candidate
Game `26666273`; Release `0.1.0+02f117c46309733599befed34516a347dff39989`, 41 verified DLLs, ZIP SHA-256 `084C763EA72DF2C7D2734DBCF154A2ADE0F922B4997742163A994354CF6FA779`. Same installed ZIP across the runs below; the acceptance helper and example mod fixture are separate. The solution passed 7,702 automated tests.

- `milestone-release-02`: 61/70 boxed IP cases passed (including all nine core cases), 1,167.2 s / 1,184.9 s through cleanup. The clone check demanded 2.0 units after the guest had travelled 1.979 and kept no final clone read. Both draws settled but the fixture did not close the last radial. After the re-entry case passed, the host's log and evaluator stopped responding; the guest saw 15.172 s without a frame and disconnected. Seven rows then timed out before their actions; no host dump or confirmed cause.
- `milestone-release-recheck-01`: 9/9 on a fresh pair, 263.5 s / 274.5 s through cleanup, no client errors. It covered clone movement (matching native/clone destination), both native draw releases with scoped cleanup, both backpack cases, cargo pod, ending, endless Heart, shaped IP and host rules. `milestone-release-crash-01`: 1/1, 88.8 s through cleanup, one marked guest lantern with the archived instance ID after an owned host crash and restart, zero errors.
- `milestone-observed-01`: 8/8 on the same three-box routing, 327.4 s through cleanup, including both save paths and both backpack rows. `milestone-observed-02`: 69/70 in 1,283.8 s / 1,301.0 s through cleanup. The host kept its listener through both last verdicts and exited normally; the original interruption did not recur. The only failure was `cargo-pod`: after Continue the guest restored cargo, then an in-run rebaseline sent it back to the menu and a second entry lost cargo. Both runs preserved Steam, display and checked native files.
- `steam-release-crash-01`: two owning accounts, 318 adapter targets and Music Share on both clients. The running guest joined the real Steam lobby by ID in 20.7 s. After the owned guest was stopped abruptly, the same host lobby and run observed departure in 8.2 s; a new guest process returned with the same account, one copy of the marked item and the same native pose in 39.9 s. The 96.1 s run closed the owned games and left Steam, display and checked native files unchanged; zero errors in the collected final client logs.
- Replacement Release `0.1.0+566ff9d316633d0cc7b8e191c114dca920bfc45c`, 41 verified DLLs, ZIP SHA-256 `6AC3118CB711A09EC0840AE5735989B473D007232099BB8C07A09BA7A695A3C7`: 7,703 automated tests passed. `milestone-cargo-fixed-01` passed 18/18 (core plus nine affected cases), 578.0 s / 594.3 s through cleanup, zero client errors (1,226 host and 1,333 member warnings), isolation checks all passed. The [cargo record](../backlog/done/1.0-cargo-pod-advances-a-guest-alone.md#same-run-checkpoint-after-continue) identifies the repair and native readbacks. `steam-cargo-fixed-01` on this ZIP passed lobby-ID join in 20.2 s, detected the crash of the owned guest in 9.3 s, and rejoined in 40.2 s with the same Steam account, one marked item and native pose delta 0. Both final logs show 318 patch targets, Music Share and no errors; cleanup matched in 98.6 s.
- `milestone-observed-03` on `566ff9d31` finished 68/70 in 1,276.1 s / 1,294.3 s through cleanup. Cargo passed. At depth 1, the stock-building census disagreed (2,227 host / 2,221 member; e.g. geotrees 124/114). The member reported a spent spike near (445, −448) without a matching host entity. Continue reapplied the other two world-entity rows but refused that row. Both peers entered native `WorldPlaceEntities` with RNG state `E6FB2A33E8E3F794DA9B8FE33389FBBC` and left with distinct states (`296627CF7136B8D408A71AC0CE2D05C5` host, `95716AA5763BBA3156CB0B74CEB148B5` member); the first differing placement decision is not yet known. The host retained its listener through the last verdict, exited normally, and did not reproduce the older interruption. Cleanup preserved Steam, display and checked native files.
- `milestone-cargo-crash-01` on `566ff9d31` passed host crash and restart in 87.7 s through cleanup, zero client errors, one archived guest marker. `placement-witness-02` replayed the captured descent seed (20/20, 169.6 s through cleanup, 2,233 buildings each, 89 sampled placement rows matched); it did not reproduce the divergence or exercise incomplete Continue. Release `d53f1c42b` then stabilized the depth-1 trap bound; it passed depth-1 census and Continue, but its 65/70 sweep refused 14 keypad and 10 trader rows during depth-2 death Continue. Bandage, CPR, the final lab and nested backpack were the other failures; the host evaluator survived the run. [Placement evidence and both fixes](../backlog/done/1.0-stock-buildings-diverge-after-descent.md#delayed-runtime-creation-can-change-a-native-structure-query).
- Release `0.1.0+05671a32395994f77e620a728516f87c3f65ce3c`, 41 DLLs, ZIP SHA-256 `89BB4C2D89D0B70BC4F6D18FB7E1CBD408671547F30FE62C95A44D79858E640A`, passed 7,706 automated tests, the traced depth-2 replay, and all nine core cases in a 16/18 focused run (446.1 s / 458.6 s through cleanup, zero client errors). `milestone-entity-crash-01` passed host crash recovery in 98.4 s through cleanup. `steam-entity-fixed-01` joined a real lobby with an already-running guest in 27.7 s; after the owned guest stopped, the host saw departure in 9.9 s and the guest rejoined in 50.2 s with the same account, marked item and native pose. Cleanup matched in 118.7 s.
- `milestone-observed-05` on `05671a323` finished 62/70 in 1,617.8 s / 1,640.5 s through cleanup. The host listener survived to the final verdict. The floor panel did not descend after the fixture clicked a moving button; later terrain setups found no breakable cells at the retained floor position. The radiation-line reading, fourth lab clamp and view-only nested item also failed their assertions. `milestone-entity-layer-02` on the same ZIP waited for the native button and input frames and passed 7/7, including the panel, census, Continue, block sync, block reconciliation, mine and radiation line (136.9 s, zero client errors). The focused recheck does not replace the full sweep.
- `milestone-observed-06` on the same ZIP finished 65/70 in 1,761.0 s / 1,784.5 s through cleanup. The host evaluator survived to the final verdict. Bandage saw no sustained bleeding; the moving floor button blocked descent; the depth-0 census then counted one fewer guest spike (2,044/2,043). The guest had triggered that spike and locally produced three native death drops at its seat; a later layout repair restored exactly one. The lethal writer was not captured. The host's Continue landed its world rows (2 applied, 0 refused), but the guest accepted entry, loaded the menu again before native generation, and did so again after reconnecting to that same restored world. The lab reached both open gates, but the member's native attack cooldown was still 13.063. `milestone-entity-readback-01` passed bandage, census and Continue on a fresh pair; the floor jump and lab walk failed before later assertions. The focused pass did not reproduce the guest entry failure, and does not clear it.
- `entry-witness-02` on the same ZIP, with a read-only entry probe, finished 66/70 in 1,755.0 s / 1,779.6 s through cleanup. The floor button and both native jumps worked, but `TraderScript.OnWillRenderObject` produced 21 host / 73 guest index errors in that case. Census and Continue passed; two separate replays of the earlier failing archive also entered successfully (a fresh guest, then one with a prior menu session). The remaining sweep failures were opening the native surgery device, the backpack not becoming ready before blood draw, and CPR commands roughly 0.56 s apart reaching the panel 0.10–0.13 s apart on its clock. No outside-case errors. **Hold release:** no clean full sweep and no reproduced cause for the prior guest menu return. True Steam invitation cold launch remains unverified: the boxed launch gate stayed unarmed, the boxed Steam restart surfaced a window before the route could be confirmed, and the boxed manifest was restored byte-for-byte without changing desktop Steam or sending an invite. Lobby-ID join is not invitation delivery.
- The same captured first-layer seed placed a native lifepod trader at (29, −519) on both clients in `entry-witness-05`. At the floor, its render callback tried to write cell (541, −6) of a 1,024 × 1,024 fluid grid before continuing to trader selection and animation (15 host / 90 guest errors). Release `0.1.0+83f5f25f23e5cb62adaa8e3479d0e8bf27e7df1e`, 41 DLLs, ZIP SHA-256 `AA97FF0EB91D137EBC85A95B307ED7B6FCE73674D9B85A61969851286E621F5F`, bounds only that write. With the same coordinate and seed, the full callback returned on both clients; trade, floor descent, depth-1 census (2,176 buildings each) and Continue passed 4/4, zero client errors, 127.5 s through cleanup (`entry-witness-06`, diagnostic seed and observer, not a stock sweep). The 7,712 automated checks include valid cells, each invalid edge and patch contract checks. The uninstrumented `milestone-observed-07` on that ZIP passed 69/70 (core 9/9), 1,666.8 s / 1,689.4 s through cleanup. The host still answered at the last verdict (471 observer rows, no dump). Two host errors came from deliberately corrupted saves; no member or out-of-case errors. The sole failure invoked trade from 93.34 units away: stock and credit changed and the belt was created, but the native pickup check correctly refused it. Floor descent, census, Continue, lab, blood draw, CPR and nested backpacks passed. The corrected fixture stages a reachable buyer, uses the same native methods and reads the new item by identity across bag, containers and wearables (`milestone-trader-reach-01`, 2/2, 2.33 units, one new carried instance and zero errors). Separate `milestone-trader-crash-01` passed on the same ZIP (114.4 s through cleanup, zero errors): three native block cells and 1,915 stock buildings retained, one marked guest lantern with the original ID and swatch after rejoining. These focused checks are separate from the 69/70 sweep. The corrected trade passed in `milestone-observed-08`, but that uninstrumented sweep on the same ZIP was also 69/70 (1,737.6 s / 1,759.6 s through cleanup). Both attacks and the guest's surgery-device entry worked; the fourth clamp was held at (−415.64, −348.58) when the test could not align its pointer with the −365 slot. Continue, host-after-continue and two archived re-entries passed (1 applied / 0 refused on the first restore; 2/0 in each re-entry). The host evaluator answered at the final verdict (508 observer rows, no dump); the earlier interruption did not recur. Whole run: host 2,375 warnings / 2 deliberate archive errors, member 2,394 warnings / 0 errors. The revised fixture steers the pointer from the measured clamp position without changing the game's hand, pain or thresholds. On the same ZIP, `milestone-lab-clamp-01` replayed the four relevant cases through native extraction, both hoses and the guest-only door unlock (4/4, 177.6 s / 190.8 s through cleanup, no client errors). This is a focused recheck, not a full pass. **Hold release:** no clean full verdict yet, and actual Steam invitation cold launch has not been exercised.
- `milestone-observed-09` on `83f5f25f2` passed 69/70 through 1,725.9 s of setup, cases and cleanup: the corrected surgery passed, both Continue paths passed and the host responded through the final verdict. Bandage did not reach the gesture: six native impacts read 4.681–18.576 bleed immediately, then zero 59–110 ms later, with skin damage still present. Host 2 errors from the deliberately corrupted save, member 0, outside-case 0. The read-only `vitals-witness-01` reproduced the overwrite even though its second attempt completed bandaging (6/6, 96.7 s through cleanup): a guest's native impact left limb 3 bleeding 7.444; next frame the valid host row was applied first and wrote zero; only then did the injury check see 0 against 0. Limb 4 in the same run was checked first (10.043 against 0), and the following host row retained 10.043. The repaired `LocalVitalsApplier` samples before a host write and rebases from the resulting body; the owner event and the host's continuous-vitals authority are unchanged. Automated ordering and authority checks pass.
- Replacement Release `0.1.0+a371e7f68da1e1a3cc4a2560088c8c041f584412`, 41 DLLs, ZIP SHA-256 `1EA1F43F8F69ECD001CF1B55503C11144EAC654A994A5E875719C9A22DD93A11`, passed 7,713 automated tests. `vitals-witness-02` passed 6/6 with the read-only observer (92.7 s through cleanup): native bleed 11.887, owner report 11.884 before the host row wrote zero, no echo on the second sample, and host merge and reseed observed. Uninstrumented `milestone-observed-10` on the same ZIP passed 70/70 registered IP cases (core 9/9; no skips), 1,846.9 s / 1,870.8 s through cleanup. Bandage, descent and census, both Continue paths, nested backpacks and final host rules passed. The host listener remained up through the final verdict (495 observer rows, no dump); that does not rule out the old intermittent host loss or guest menu return. Host 2,135 warnings and 2 errors from deliberately corrupting a save; member 3,072 warnings and zero errors; outside-case errors zero. `milestone-vitals-crash-01` on the same ZIP passed 1/1 (106.0 s / 121.6 s through cleanup): the three sampled block cells and 1,932-building census matched after restart; the rejoined guest held one marked lantern with the archived ID and swatch, with zero client errors. Cleanup confirmed owned clients and listeners closed, Steam and display unchanged, and checked native files unchanged. Earlier failed control: `coordinated-01` used this ZIP for the isolated host. Steam created a real lobby and `InviteUserToLobby` returned success with no guest game running. The recipient saw the invitation and clicked Join Game, with no visible response. During the four-minute observation no guest process or endpoint appeared, and the boxed test launcher's log did not advance. The attempt used a temporary boxed route through that launcher, not Steam's normal direct launch of the retail executable; it proves delivery, not a defect in the normal path or in CUO's cold-join handling. The temporary boxed manifest was restored byte-for-byte, owned game and listeners closed, and checked native files and display were unchanged. Desktop Steam stayed running and advanced only its normal last-played timestamp. `normal-01` repeated the genuine invitation on this ZIP using both clients' original Steam install routes and the official guest executable, with 41 candidate DLLs and seven duplicate paths verified in the guest's sandbox overlay. The recipient clicked the new invitation. No sandboxed guest process, evaluation endpoint or app-launch log appeared during four minutes of observation; the host still reported the same Steam lobby and run. This reproduces the pre-process symptom without the temporary launcher, not a cause or a CUO join verdict. The host was closed, all 48 checked paths returned to their pre-test state, and the original launch routes, checked native files and display were preserved. Steam cold join, reconnect, and character and item continuity on this ZIP remain unverified; earlier running-client lobby-ID tests and the IP sweep cannot stand in for them.
- After Steam1 updated from `1792618285` to `1794536281`, the same native Steam probe that previously exited inside `SteamAPI_InitFlat` finished with result 0, without CUO or Unity. The repair copied only the two inherited update-rename sources (`steam.exe` and `friends/friend_join.wav`) into the boxed overlay and restarted only boxed Steam; Steam applied its own pending package. The test does not separate update and restart effects. `steam-current-reconnect-04` then passed on the same `a371e7f68` ZIP: isolated host created a real Steam lobby, an already running guest joined by ID, the old guest exited abruptly and the host observed departure in 11.71 s, and a new guest process rejoined the same lobby and run under the same Steam identity. One marked lantern retained its exact instance ID, native position differed by 0.001 units, and both test clients and listeners closed with Steam, display and sampled native files unchanged (135.25 s through cleanup). This is current-candidate Steam continuity, not a cold invitation retest.
- After the Steam1 repair, a fresh real invite in `normal-03` used the same ZIP and Steam's unchanged retail launch route. The previously closed boxed game started 15.89 s after invite dispatch with the exact Steam-supplied `+connect_lobby` argument, initialized Steam and entered the intended lobby 22.67 s after dispatch. These intervals are from dispatch, not click. The guest then loaded `cuo.example.machine`, which the isolated host did not have; both sides recorded the expected synchronized-mod refusal. This proves real invite delivery, cold process startup and Steam lobby entry, not a CUO-world handshake. The isolated archive root was observed and all seven cleanup/protection checks passed. `normal-04` retried on the same ZIP after permanently aligning the boxed plugin directory with the isolated host: 73 visible files and all staged SHA-256 hashes matched. The recipient clicked the real Steam invite with the game closed. Steam's boxed retail launch started the guest at +7.60 s from dispatch with the exact lobby argument and the guest was verified in the same world at +35.43 s from dispatch. The guest used its isolated archive, joined over Steam with the expected identity, and the host confirmed the handshake, lobby and run. Boxed Steam logs independently recorded the launch and argument; desktop Steam logs recorded neither. The copied guest log had no errors through the verdict. All eight cleanup checks passed; both Steam clients remained online and the aligned boxed plugins stayed in place. The two-account test covers the normal Steam launch and CUO entry on the same tested package, not alternate installs or mismatched builds.
- On the later `497723e8d` Release, the isolated [borderless Steam controls](../development/session-aging-baseline.md#short-steam-control-across-a-guest-restart) proved late join, same-lobby rejoin after actual guest process loss, and paired Unity samples before and after replacement. A separate [host-loss control](../development/session-aging-baseline.md#steam-control-after-forced-host-exit) distinguished a known host exit from a live guest returning to the menu. Neither control covers a friend invitation on this Release or long gameplay.

## Gates

Run the canonical commands from [`AGENTS.md`](../../AGENTS.md) before committing code
changes. The normative source-shape gate is part of `dotnet test`:

- `tests/CasualtiesUnknownOnline.NormativeGates.Tests` checks `using` directives and aliases with Roslyn and ports the former `tools/check-*.ps1` gates to
  `SourceShapeGateTests` and `RepositoryGateTests`. See [`normative-gates.md`](normative-gates.md) for the
  inventory of each rule's automation status.

The source/repo gate suite is now:

- `SourceShapeGateTests.GameStateIsolation_NoForbiddenReferencesOrTokens` — GameState project isolation
- `SourceShapeGateTests.ItemAuthority_NoDirectProjectionMutation` — item projection ownership
- `SourceShapeGateTests.NoLegacy_NoRemovedDualArchitectureMarkers` — no `Shadow`/`Legacy`/`Compat`/`Dual`/removed marker
- `SourceShapeGateTests.CommandAuthority_EveryGameCommandDeclaresAuthority` — every `GameCommand` declares authority
- `SourceShapeGateTests.KernelShape_NoStringKeyedStateOrHashtable` — no string-keyed/Hashtable kernel state

The main test project also carries the runtime anti-rot gate:

- `TestClassSizeGateTests.NoTestClass_ExceedsTheCaseLimit` — no test class may
  exceed 40 real xUnit cases/data rows, including `MemberData` expansion and
  inherited/static test methods; the counting and limit contract is asserted by
  `TestClassSizeGateTests.CaseCounting_SeesMemberDataRowsAndFlagsTheLimit`.
- `PatchContractRowParityTests` / `GameAssemblySnapshotTests` / `SnapshotJsonTests`
  (`ContractTool/`) — the game-update contract toolchain's own gates: the tool's
  metadata-derived rows equal `PatchInventory.BuildContracts`, the real-assembly
  snapshot is byte-reproducible above a census floor, and the snapshot reader
  refuses an artifact whose declared census disagrees with its rows. The flow is
  [`game-update-runbook.md`](../development/game-update-runbook.md).

Pure documentation-only changes skip build/test/gates; run `git diff --check` and
review the diff. If a documentation change accompanies code, run the full gates.

## Kernel and domain test architecture

- **Kernel contracts** — same Command + State + Context produces same Decision;
  Event Reduce is deterministic; Batch atomicity; Operation idempotency; revision
  monotonicity; checkpoint round-trip equivalence.
- **Domain property tests** — generated operation sequences check item unique
  location/acyclic containers/no Terminal resurrection, player death/backpack/drop
  consistency, trap illegal states, damaged/removed entity behavior, and epoch
  isolation.
- **Replay and differential testing** — `.replay` traces drive both the legacy and
  kernel paths and compare only semantic facts, not internal call counts/log text.
- **Adapter contracts** — one native user operation produces exactly one Observation;
  RemoteApply does not echo; projection rebuild does not produce a local Command;
  display proxies do not enter authoritative capture.
- **Golden wire contract tests** — `tests/CasualtiesUnknownOnline.Tests/Protocol/ProtocolCodecTests.cs`
  locks the wire framing/encoding contract.
- **Network simulation** — virtual-time latency/duplication/reordering/loss/
  disconnect/checkpoint/reconnect tests; reliable batches converge, state streams
  converge on the next subsequent state.
- **Test replacement principle** — when a deep-module interface covers behavior,
  delete tests that lock old shallow cooperation order; keep wire golden tests,
  adapter contracts, domain model tests, property tests, and user-observable replay
  tests.

## Evidence chain

For a mechanism, prefer this order:

1. **Source** — a `src/...` file path (and line when available) proving the
   implementation.
2. **Behavior test** — a test name in `dotnet test` proving the runtime behavior.
3. **Replay/simulation** — a `.replay` trace or network-simulation test proving
   convergence under delay/reorder/loss.
4. **Self-check fact sheet** — a `docs/evidence/selfchecks/<topic>-selfcheck.md`
   recording the delivery cycle, verification design, and evidence.
5. **Acceptance record** — a two-client reading on the deployed game under
   `docs/evidence/acceptance/`, used when the behaviour only exists in a live
   session (for example `bandage-consumed-minigame-ends-20261106-e.md`: the
   remote bandage minigame closes when the item is spent,
   `cross-player-eat-replacement-20261106-g.md`: a replaced fruit lands in the
   owner's slot instead of dropping at their feet, and
   `remote-medical-stage-2-shrapnel-20261106-h.md`: the last shrapnel piece
   ends the shared session `Completed` with the limb's final state, and
   `remote-medical-stage-2-shrapnel-20261106-k.md`: two operators remove
   different pieces inside one shared shrapnel session, and
   `remote-medical-stage-2-shrapnel-20261106-n.md`: a bystander's client runs no
   minigame while the operators' clients do, and
   `remote-medical-stage-1-injection-session-20261106-o.md`: a handshake carrying a
   retired protocol number is refused by the host's version gate and the running
   session survives).

## Self-checks

[`selfchecks/`](selfchecks/README.md) holds the per-delivery fact sheets. They are
audit records, not open-work status: [`MANIFEST.md`](selfchecks/MANIFEST.md) is the
register that goes with them, and a sheet whose row is `historical` — the sheet itself
carries the `HISTORICAL` banner — is not current evidence. A `current` row only means
nothing has superseded the sheet, so read it before citing it. Key
architecture-evolution self-checks:

- Phase A–C: historical phase evidence, superseded by later phases:
  `phase-a-kernel-foundation-selfcheck.md`,
  `phase-b-item-authority-selfcheck.md`,
  `phase-c-protocol-core-selfcheck.md`
- Phase D: `phase-d-full-domain-migration-selfcheck.md`
- Phase E: `phase-e-legacy-inventory-selfcheck.md`

### Self-checks worth opening first

These are the seeds most useful for verifying active mechanisms; the register above says
which of them something has since superseded.

| Selfcheck | Domain |
|---|---|
| [`phase-d-full-domain-migration-selfcheck.md`](selfchecks/architecture/phase-d-full-domain-migration-selfcheck.md) | Architecture |
| [`phase-d-high-frequency-stream-unification-selfcheck.md`](selfchecks/architecture/phase-d-high-frequency-stream-unification-selfcheck.md) | Protocol/Architecture |
| [`phase-d-players-shadow-selfcheck.md`](selfchecks/architecture/phase-d-players-shadow-selfcheck.md) | Players |
| [`phase-d-world-entities-shadow-selfcheck.md`](selfchecks/architecture/phase-d-world-entities-shadow-selfcheck.md) | World/Entities |
| [`phase-e-legacy-inventory-selfcheck.md`](selfchecks/architecture/phase-e-legacy-inventory-selfcheck.md) | Architecture |
| [`netmsg-registry-selfcheck.md`](selfchecks/protocol/netmsg-registry-selfcheck.md) | Protocol |
| [`world-entry-completion-selfcheck.md`](selfchecks/world/world-entry-completion-selfcheck.md) | Protocol/World |
| [`item-keyframe-state-selfcheck.md`](selfchecks/items/item-keyframe-state-selfcheck.md) | Items |
| [`container-content-sync-selfcheck.md`](selfchecks/items/container-content-sync-selfcheck.md) | Items |
| [`custom-item-data-state-selfcheck.md`](selfchecks/items/custom-item-data-state-selfcheck.md) | Items |
| [`remote-backpack-container-take-selfcheck.md`](selfchecks/items/remote-backpack-container-take-selfcheck.md) | Players/Items |
| [`remote-container-destroy-authority-selfcheck.md`](selfchecks/items/remote-container-destroy-authority-selfcheck.md) | Items |
| [`respawn-rules-selfcheck.md`](selfchecks/players/respawn-rules-selfcheck.md) | Players |
| [`trader-recruit-selfcheck.md`](selfchecks/enemies/trader-recruit-selfcheck.md) | Players |
| [`chat-selfcheck.md`](selfchecks/ui/chat-selfcheck.md) | UI/Protocol |
| [`host-ban-selfcheck.md`](selfchecks/session/host-ban-selfcheck.md) | Players/Protocol |
| [`ip-direct-selfcheck.md`](selfchecks/protocol/ip-direct-selfcheck.md) | Protocol |
| [`partial-aware-gate-selfcheck.md`](selfchecks/tooling/partial-aware-gate-selfcheck.md) | Architecture/Tooling |
| [`simtrace-diff-selfcheck.md`](selfchecks/tooling/simtrace-diff-selfcheck.md) | Tooling |
| [`game-update-contract-toolchain-selfcheck.md`](selfchecks/tooling/game-update-contract-toolchain-selfcheck.md) | Tooling |
| latest architecture-split sheets (`world-service-split`, `item-service-split`, `mod-service-split`) | Architecture |
| [`tutorial-claw-stream-selfcheck.md`](selfchecks/world/tutorial-claw-stream-selfcheck.md) | World/Entities |

Domain fact sheets are named by mechanism (for example, `carry-interaction-selfcheck.md` and `fluid-presentation-selfcheck.md`).

## Replay and simulation

The replay archive lives under `tests/.../Replays/*.replay` (one step per line on a
monotonic timeline). `ReplayRunner` dispatches by domain:

- `ItemSimWorld` — item-domain scenarios;
- `EntityEventSimWorld` — entity/fluid scenarios;
- `BlockBreakReplayWorld` — block-break scenarios;
- `TradeReplayWorld` — trade scenarios.

The legacy-vs-kernel semantic diff (`ItemSimWorld.CompareKernel`) is item-domain only; entity, fluid, block-break and trade replays do not perform it.
[`compare-itemtrace.ps1`](../../tools/compare-itemtrace.ps1) compares a real log against a replay `SimTrace`.

## Evidence for a change

Report each check's coverage. Link live evidence from the ticket and name the artifact and unverified cases. See the [working agreement](../../AGENTS.md).

## Related pages

[Architecture](../architecture/current.md) · [Domains](../architecture/domains.md) · [Protocol](../architecture/protocol.md) · [Decisions](../decisions/active.md) · [Open work](../backlog/README.md)
