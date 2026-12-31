# Movement in restored worlds

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Issue 12a

## Design

[Saves and recovery](../../design/cross-cutting/saves-and-recovery.md) in `docs/design/cross-cutting/saves-and-recovery.md`.

## Expected outcome

Build up a concentrated field of floating items with `spawncategory`. Save, fully restart the game, resume the world and move through and beyond the cluster. The guest sometimes freezes for a fraction of a second while moving. The pauses seemed to ease later and did not recur after moving down and away from the cluster. This concerns individual stalls even at a high average frame rate. Compare both peers and distinguish simulation, presentation and network delays. The separate permission loss belongs with remembered cheat grants.

Both players should retain control as the guest passes the pile, returns for
an item and leaves. They should agree on the items and the pickup. Keep
normal gravity for new drops and recreate floating piles only in test worlds.

## Outcome on 2026-12-31

The host now preserves the collision mode of stationary drops on Continue.
The guest skips duplicate terrain writes when the host confirms a change.
After a full restart both clients retained all 171 items and agreed on
the guest's pickup and release. Neither recorded a movement frame of
100 ms or more. The December 26 logs lack frame timings, so the cause
of that particular guest pause is unknown. Reopen this ticket if it recurs.

## Observations on `97b841330`

Both clients reported matching generation stage markers. During entry the guest logged 207 item creations within one second, including 57 objects of 52 types in a single 16 by 16 area. This does not establish when their renderers or resources first became active. Gaps in log output are not frame times. After continuing, the guest applied 4,405 consecutive kernel revisions. The movement reports do not include frame timings. Periodic checkpoints process hundreds of duplicate item rows. One loose foliage item drew 109 position corrections over about 77 seconds. Compare movement, idle, checkpoint and sustained-use costs separately. After descent the guest bound 275 of 377 generated items, created 102 and discarded 103 local extras. Check whether this is expected reconciliation or avoidable churn. The failed sends in the departure case targeted a different peer.

## Diagnosis and changes

On the original build, the restored guest processed 166 loose-item
snapshots, roughly one every five seconds, and 21 checkpoints. The
first checkpoints found the items already present. Reconciliation
adopts an unbound local item with the same definition within 1.5 units.
Differences outside that rule require an authoritative copy and removal
of the extra. The totals alone cannot explain why generation diverged.
Reject other definitions before asking Unity for components and transforms.

Loose items can start simulation before coming into view. The native
world enables a five by five region of 64-tile chunks. A separate event
during descent carves a cavity and creates a capsule. Repeated support
checks used to enumerate every building for each affected cell. Reuse
building and trader lists within a single service update. Invalidate on
creation and world changes, check live state at each use and clear the
lists at the end of the update. For the periodic trap repair, collect
components once in instance order, then apply the original per-type
rules, including the inactive-object exceptions.

## Run sheet

- [x] Automate the cold start on an owned pair. Keep the same disposable players and save, separate the two log windows and check both directions of travel. Distinguish a successful replay from a frame-time observation.
- [x] Reject duplicate identities, wrong definitions and missing saved items. Check the guest pickup and release on both clients.
- [x] Correlate the two timelines and reproduce the setup with a disposable dense world before and after a full restart.
- [x] Compare a cold approach from outside the camera, a second pass and travel far away. Separate visibility and asset activation, physics wakeups, garbage collection and network work. Preserve a dense test case even after the gravity change.
- [x] Measure frame spikes and relevant work during movement. Check item visibility, interaction and persistence after the fix.
- [x] Measure repeated chunk refreshes separately from item visibility. Check the order of notifications and complete tile state, including corrections outside the last changed cell.
- [x] Hold the guest route and the number of solid cells constant. Compare the first probe crossing with a second descent on the same map. Measure local carving separately from receiving the replies and require the same cavity on both peers.
- [x] Place a block on the guest and hit it before the host replies. Check that a second hit after confirmation adds to the first on both peers. Recheck clearing, support, drops, sounds and repair.
- [x] Check the host's first physics activation of a concentrated restored pile and a guest throw at a one-cell wall.
- [x] Correct the measured stalls and repeat the guest route after a full restart. Record the limits of the comparison with the original guest report.

## Evidence for 2026-12-27

Acceptance on two owned direct-IP processes loaded
`0.1.0+808c781098495ece247b3cf35d1206b1e4cb8616-dirty`, 375 verified
patch targets on each. Final adapter, runtime and plugin SHA-256 prefixes
were `BD8FA55D979E`, `C730A831ADA5` and `CBE01D84D724`. The solution built,
899 focused and 948 normative tests passed and scoped format passed with a workspace loading warning.

The original `dense-movement` measurement used three 57-definition groups
and suspended the central pile for this test only. It copied the synthetic
save between two runs. Use the automated restart below for current builds
so that the players keep their identities. The guest uses a fixed flight
path while the host remains at spawn. A pilot with artificial two-second
spikes from polling was discarded.

On identical restores of the first fixture, the 61 central bodies woke
before any came into view. All 61 rendered on the guest. Guest maxima
before and after the changes, in milliseconds, were 32/24/24/52/51 and
29/24/34/28/66. The host's descent peak fell from 112 to 44 ms, including
100 and 31 ms receiving packets respectively. On an intermediate build,
114 ms of receive work included no single packet over 19 ms. Treat these
as observations from individual runs. The largest guest interval after
the change occurred with the pile inactive and only 21 ms in receive.
Neither first visibility nor a collection consistently coincided with it.
A separate check on the same save found identical order and membership
for 251 components across 24 types on both peers. The grouped scan took
3.6/3.4 ms versus 36.9/32.0 ms in individual lookups on host/guest.
This scene contained no inactive matches.

On a second world, the final build retained all 57 central IDs across
a full restart. All 57 rendered on both guest passes. A guest pickup
and release of a bandage kept its ID on the host in both runs. Host
peaks were 43 ms fresh and 39 ms restored. Guest phase maxima were
25/36/32/40/55 ms fresh and 34/23/51/34/40 ms restored. A separate
520 ms guest interval occurred during entry, before sampling. Each of
the three final density cases logged one host and two guest warnings
with no in-case errors. These covered sample content and a guest
custody discrepancy on entry. In the second restore the guest went
from 536 rows and 540 objects to 540 and 540 within one second. The
host sent 532 loose items and the guest received that count.

`remote-trade` passed in both directions with no warnings. In
`mounted-building`, mount damage, opening and Continue passed. Both
peers listed 359 items after Continue with the same fingerprint and no
missing, unknown or duplicate IDs. Its seven host and four guest warnings
included the sample item, a cut missing a report, a snapshot correction,
stale traffic, disconnection during session changes and temporary custody
differences. There were no in-case errors in these two regressions.

## If the pause recurs

Compare the two clients' logs at the time of the pause. Separate movement
from saves, entry, transitions and test commands.
Since December 29, `[FrameGap]` logs each interval of at least 100 ms at
Information or Trace. Dispatch, the slowest packet and the heaviest packet
group overlap the CUO update. Do not add these to the interval again.

The December 31 build replaces the always-zero age with elapsed times from
CUO update end to late update end, then to the first fixed step or next
update, between the first and last fixed callbacks and from the last to
the next update. Missing callbacks leave those fields empty. Check focus,
time scale and collections. These boundaries include other scripts and
engine work. They cannot isolate physics, GPU time, asset loads or transit.
Recheck the affected route after isolating a cause.

## Repeat the two-client measurement

Use the [acceptance preflight and test build](../../acceptance/workflow.md#1-entry-and-scope)
with an idle pair and a new output directory.

```powershell
dotnet run --project tools/acceptance/host -- run --game-dir $game --out $run --owned --fresh --suite dense-movement --cold-continue
```

The launcher owns the two disposable profiles across both starts. It closes
both clients normally, checks that the display settings have been restored
and starts a second pair against the same scratch save. There is no need to
copy a save or a profile. The first report covers a new world. The report
under `continued` covers Continue in new processes. Each must pass separately.
Omitting `--cold-continue` on a fresh run measures only the first half.

Three category commands now put three copies of each definition within a
single camera view. The sample records the new instances before native
registration. Existing loot cannot substitute for a missing copy or the
guest's pickup. Both starts check the pair, saved identities, definitions,
both guest passes, host custody and release on both clients. Each includes
three descents on the same route with the probe suppressed, enabled and
already spent. The case waits for the recorder messages outside the game
threads. Each phase reports frame intervals in microseconds. Read the counts
of intervals at or above 100 ms separately from the functional verdict.
The threshold flags a sample for investigation, without attributing the
delay to a particular subsystem. The event columns give elapsed milliseconds,
gap, active and visible counts, collections, CUO update, adapter tick,
loose-item snapshot, checkpoint restore, chunk visibility, packet dispatch,
trap scan, remote spawn, longest packet and its type. The remaining columns
give chunk time and count, circle time and count, block callbacks, support
checks, guest reports and the native world update. The phase's `terrain`
array gives the same six operations as time/count pairs. Work durations
are nested and cannot be added together.

## Cold Continue on 2026-12-31

Direct IP on game 27388784, pre-commit `0.1.0+62f81b410-dirty` with
acceptance assembly SHA-256 prefix `92124614BCC0`. Both starts verified
381 patch targets per process. The first attempts found a recipe name
collision and a completion signal sent to Unity's optional disk log. The
recorder now sends its own BepInEx message. Both attempts were excluded.

One complete replay passed. The host saved 57 distinct central items.
The same two players returned in new processes with all 57 IDs and
definitions intact. The guest's visible counts peaked at 57 and 56 on
the first trip and 57 and 57 after Continue. In each run the guest picked
up a bandage, the host recorded guest ownership and both clients found
the original item back on the ground.

| Run | Wall / shared setup / case (s) | Host / guest frames | Host / guest peak (ms) | Host / guest warnings |
|---|---|---|---|---|
| Fresh | 61.3 / 2.9 / 57.6 | 2,263 / 1,835 | 53.2 / 37.2 | 1 / 2 |
| Continued | 78.7 / 3.4 / 74.6 | 2,081 / 1,787 | 28.3 / 31.6 | 3 / 1 |

Neither case logged errors. The sandbox guest lacked Steam at startup.
The restored host briefly had four carried rows without objects. Both
peers subsequently reported 525 rows, 525 objects and zero differences.
No movement interval reached 100 ms. The sample excludes startup, evaluations and the save.

### 2026-12-31 follow-up during the write check

The [archive transaction check](world-save-cost.md#two-client-check-on-2026-12-31)
records the build, procedure, counts and restart result. The guest saw 57
central items on both crossings in each run. Both runs also captured a
long interval about 19.1 seconds into the sample, on the way out, with no
central items active or visible at the end of that frame.

| Run | Host / guest frames | Host / guest peak (ms) | Guest CUO update / packet handling within it (ms) |
|---|---|---|---|
| Fresh | 2,367 / 1,932 | 57.0 / 108.0 | 33.7 / 31.8 |
| Continued | 1,999 / 1,856 | 71.8 / 131.2 | 37.3 / 34.9 |

Both runs recorded a burst of block changes, a building losing support,
drops and a probe appearing near the same point. The slowest individual
guest packet was a block change (2.2 and 2.6 ms). Neither interval recorded
a collection, an item snapshot apply or a checkpoint restore. These readings
do not explain the whole frame or isolate a cause specific to Continue.
The terrain comparison below separates the probe event from a repeat descent.

## Terrain cost

Crossing the early-layer probe threshold clears a circular space before the
probe appears. Each write asks the engine to refresh all 4,096 positions of
the containing chunk, including on the guest receiving an acknowledgement.
A movement fix must leave the same terrain and preserve immediate support
loss, drops, sounds, late join and restore. Check a controlled burst on the
same chunk and keep the actual descent measurement separate.

### Chunk comparison on 2026-12-31

During play the adapter reads the whole live tilemap into a rented buffer
and compares each cell with the block table. It skips redundant writes for
empty cells and ordinary tiles. Custom tiles keep their native refresh.
The buffer is returned before the chunk event fires. A later write, even
from an event listener, reads the map anew. Generation, a different world
and an incomplete tile read keep the original refresh path.

Both direct-IP clients ran game 27388784 and Debug Acceptance
`0.1.0+71b000487-dirty`. The control adapter had SHA-256 prefix
`3B270EDA6EDA` and 381 installed targets. An isolated comparison after
the movement sample changed two opposite corner tiles before each
refresh. One warm-up and 12 timed calls per method used the same chunk.
The host and guest saw all 39 ordered callbacks and all 4,096 tiles
matched after every method.

| Time for 12 calls | Host | Guest |
|---|---:|---:|
| Native refresh | 4.78 ms | 4.52 ms |
| Write the full rectangle in one call | 2.75 ms | 2.38 ms |
| Read the rectangle and update differences | 0.93 ms | 0.94 ms |

The revised adapter had SHA-256 prefix `55BFEC5C0C8C` and 382 installed
targets on both clients. Repeat with `dense-movement --cold-continue`
as above. After sampling, each client alternated three stale cells
(two corners and one off the diagonal) with unchanged refreshes. All
four checks observed 13 notifications after the tiles were correct,
including warm-up, and zero tile differences. The 12 timed calls took
1.13/0.88 ms on host/guest when fresh and 0.93/1.01 ms after Continue.

| Run | Wall / setup / case (s) | Host / guest frames | Peak (ms) | Warnings |
|---|---|---|---|---|
| Control | 59.7 / 2.9 / 56.0 | 2,242 / 1,981 | 33.5 / 28.4 | 1 / 2 |
| Revised fresh | 59.7 / 2.9 / 56.0 | 2,435 / 1,989 | 59.4 / 34.3 | 1 / 2 |
| Revised continued | 73.5 / 3.7 / 69.1 | 2,150 / 1,929 | 28.8 / 33.7 | 2 / 1 |

All three passed without case errors. The guest saw 57 items on both
crossings each time. Both revised runs confirmed the guest's bandage
pickup on the host and its release with the same ID on both clients.
Both players and all 57 IDs and definitions survived the restart.

During descent in the revised world, 16 host and 32 guest refreshes
took 1.26 and 2.49 ms in total. The same counts after Continue took
1.40 and 2.92 ms. The control world triggered only two and four calls.
The comparison within one chunk isolates the per-call saving. Varying
terrain and event counts prevent a direct comparison of the frame peaks
or an attribution of the original field incident.

### Terrain regression

The same revised adapter passed 11 direct-IP cases in 327.5 s, including
34.0 s shared setup. Both clients verified 382 targets. Repeat the cases
below together with a fresh owned pair. Neither client logged an in-case
error. There were four warnings outside the cases.

| Cases | Observations | Host / guest warnings |
|---|---|---|
| `world-fingerprint`, `block-sync`, `world-fingerprint-after-mutation`, `block-reconcile` | Native terrain matched across both clients before and after mining. Changes crossed both ways and the guest recovered two missed changes. | 0 / 0 |
| `world-commands`, `place-structure` | Both clients received the edits and the structures survived Continue. The save recorded foreground wood and background glass in the same cell. | 9 / 5 |
| `mine-blast`, `mounted-building` | The peers agreed on the blast. The supported plant retained 39 health and the opened container stayed open after Continue. | 8 / 4 |
| `block-place-sound`, `block-break-sound` | Placement and break playback passed. One host break and two adjacent guest breaks each triggered one rock sound on the receiving peer. These are playback counts, not listening tests. | 0 / 0 |
| `late-join` | The member entered the host's running world. | 2 / 1 |

Warnings included session changes, sample content, inventory corrections
from character snapshots and temporary custody differences. The final
custody checks on both clients had zero mismatches. The launcher closed
its clients and verified the configuration restores.

Three capability checks then found that the installed chunk patch had
no owner in the startup report. The final adapter (SHA-256 prefix
`5DE9AC7A497C`) adds it to the World capability. The chunk code is
unchanged. The focused pre-deployment checks now include the catalog.
After deployment both clients reported 382 verified targets, 11 dynamic
rows and all 44 World contracts ready. The fresh `block-sync` and
`block-reconcile` recheck passed in 49.6 s including 29.2 s shared
setup. Neither case logged a warning or error. Three warnings and no
errors occurred outside the cases.

### Matching terrain replies on 2026-12-31

The guest used to rewrite each block on receipt of its own confirmation.
The channel now acknowledges the report as before, and the shared applier
compares materials. When they match, it leaves the chunk, seating listeners
and any damage to the new block alone. A different material still applies.
A claimed break of a standing block still plays through the native damage
roll. Three native-table tests reached a second chunk refresh before this
change and pass without a tilemap afterwards.

Repeat the cold run above. A 13 by 13 wood patch covers the probe site
before the save. The guest crosses the native depth threshold at a fixed
cell, then repeats the descent after the one-time event. Only the test
guest has its eligibility temporarily enabled. Both runs require 109
solid inner cells beforehand, all 109 empty afterwards and 60 solid
surrounding cells throughout the two readings. A second circle fails the
comparison. The host stays at spawn.

Both variants used direct IP on game 27388784 and Debug Acceptance
`0.1.0+4b3e46494-dirty` with 65 verified files and 382 targets per client.
The control adapter and acceptance SHA-256 prefixes were `AA065464973B`
and `47D4502D5D2A`. The revised pair used `3C1FD8866ABD` and `3D738EF053AF`.

| Run | Wall / setup / case (s) | Host / guest frames | Guest refreshes / time (ms) | Guest peak on first / repeat descent (ms) | Host peak on first / repeat (ms) |
|---|---|---|---|---|---|
| Control fresh | 67.4 / 3.5 / 63.0 | 2,804 / 2,406 | 218 / 18.13 | 52.4 / 34.5 | 33.9 / 31.7 |
| Control continued | 78.0 / 3.6 / 73.6 | 2,549 / 2,373 | 218 / 18.01 | 51.4 / 17.2 | 35.0 / 20.8 |
| Revised fresh | 66.1 / 3.2 / 62.1 | 3,142 / 2,506 | 109 / 7.67 | 36.9 / 32.4 | 30.4 / 29.3 |
| Revised continued | 73.9 / 3.2 / 69.9 | 2,645 / 2,390 | 109 / 9.01 | 38.4 / 17.3 | 55.9 / 20.5 |

All four passed. Each guest sent 109 reports. Each host refreshed 109
times. Neither peer refreshed the area on the repeat. All 57 items were
visible on both passes, the same players and items returned and both
clients agreed on the guest pickup and release. Warnings on host/guest
were 1/2 fresh and 2/1 continued in each variant, with no in-case errors.
No measured interval reached 100 ms. The revised continued host peak
included 40.7 ms in packet handling and 9.4 ms in remote spawn. Only the
route and cavity were held constant across builds.

The revised build passed a separate nine-case run in 177.8 s with 29.1 s
of shared setup. Repeat on a fresh owned pair. In `block-sync` the guest
placed rock and struck it in the same update. The first reading had
5 damage while the placement was pending. Both sides read 5 after the
reply and 10 after the second hit. Removing the rock cleared the damage
on both sides. `world-fingerprint`, `world-fingerprint-after-mutation`
and `block-reconcile` agreed on terrain and recovered two missed writes.
`mine-blast` reported one settlement per trigger. In `mounted-building`
the plant kept 39 health across Continue and the container dropped one
item. `block-place-sound` and `block-break-sound` passed, including one
remote playback per break in both directions. `late-join` admitted the
guest to a running world. The building and join cases had 5/4 and 2/1
host/guest warnings respectively, with 1/2 outside the cases and no
errors in the suite. Both configurations were restored and verified.

### First simulation of restored drops on 2026-12-31

In an initial concentrated sample the host stalled for four consecutive
frames (143, 462, 422 and 198 ms) as a guest approached 177 loose items.
Continue had forced continuous collision detection on the entire pile.
The host now retains the existing mode at zero velocity and spin. A moving
or spinning drop still enables continuous detection on creation, adoption
and re-placement. Guest prediction, gravity and saved rows are unchanged.

Repeat the cold run above on game 27388784. Both direct-IP pairs used
Debug Acceptance with 65 verified files and 382 targets per client. The
control used `0.1.0+9885b45d8-dirty` (adapter and acceptance SHA-256
prefixes `4B1712DD7D45` and `F73B193782BB`). The fix used
`0.1.0+8479b0b9a-dirty` (`62213A15E9A1` and `223F23330653`).

| Run | Wall / setup / case (s) | Host / guest frames | First pass peak (ms) | Route peak (ms) | Gaps ≥100 ms |
|---|---|---|---|---|---|
| Control fresh | 70.3 / 3.0 / 66.6 | 3,769 / 3,054 | 21.0 / 19.8 | 51.7 / 37.3 | 0 / 0 |
| Control continued | 82.0 / 3.1 / 76.4 | 2,779 / 2,789 | 1,030.8 / 22.8 | 1,030.8 / 41.9 | 17 / 0 |
| Fixed fresh | 70.2 / 3.7 / 65.9 | 3,543 / 2,991 | 89.2 / 41.7 | 89.2 / 44.3 | 0 / 0 |
| Fixed continued | 80.6 / 3.7 / 76.2 | 3,364 / 2,909 | 46.7 / 37.2 | 46.7 / 39.5 | 0 / 0 |

Only the continued control failed. All 171 stationary drops differed
from their prefab mode. The host peak had 171 simulated items, none
visible, 7.8 ms of CUO update and no collection or terrain refresh.
All 171 modes matched after the fix. Both pairs saw all 171 on both guest
passes, retained the same players and items on Continue, picked up and
released a spawned bandage and cleared exactly 109 cells once. Warnings
were 1/2 fresh and 2/1 continued with no errors. The worlds differed
across builds. The regression reproduced on the host in a synthetic pile.

Run `world-commands` on a fresh pair for the throw regression. After rejoin
and Continue the guest picked up the same circuit board and threw it at
full force. Both measured 70.36 horizontal units/s. The host saw continuous
mode for all 163 samples, a maximum x of 1.27 before the wall at 2 and a
landing within 0.16 units of the guest copy. The case passed in 83.6 s
(114.6 s wall, 29.9 s shared setup) with 5/3 warnings, three outside the
case and no errors. Both clients restored their configurations.

A later render trace could not establish wall contact. On Debug Acceptance
`0.1.0+ff4d3bc4f-dirty` (plugin/runtime SHA-256 prefixes `60762E26699D` /
`90D0444F1FA3`), `world-commands` now samples contacts after each physics
step. Both clients measured 65.15 units/s. All 65 host steps used continuous
detection. Contact was at x = −0.003 on the wall at 0, and both landings
matched. Pass in 113.1 s including 29.4 s setup and 82.6 s case, 6/3 warnings
and three outside, zero errors. Both clients verified 382 targets. Across
88 host and 28 guest gaps, the timing segments summed to within 0.2 ms of
each total. Test commands and transitions contribute to these intervals.
