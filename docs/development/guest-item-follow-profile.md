# Guest world-item follow: where the frame time goes

Use these IP-direct measurements when deciding which part of guest item follow to optimize. The [runtime frame baseline](runtime-frame-baseline.md) covers other parts of the frame and the earlier lookup work.

## Guest item follow under a denser drop load

`ip-active-pair-20261202-08` used CUO `df7dd2aeb`, game `26666273` and the
same boxed IP-direct display and speed controls as the active-play run.
Both players stayed still in one surface world. The host's native item
factory dropped 64 bandages nearby and later removed only those objects
through normal destruction. A five-second transition preceded each sample.
The same 64 network IDs resolved to standalone, followed guest objects in
both dense windows and were absent from both normal windows. The guest
follow table had exactly the counts below throughout each window.

| Window | Guest targets | Guest frames | Follow mean / p95 (ms) | Guest frame p95 (ms) | Host frame p95 (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Normal 1 | 246 | 750 | 0.584 / 0.733 | 12.673 | 14.077 |
| Dense 1 | 310 | 579 | 0.938 / 1.397 | 16.926 | 18.290 |
| Dense 2 | 310 | 608 | 0.790 / 1.014 | 15.310 | 15.426 |
| Normal 2 | 246 | 745 | 0.596 / 0.770 | 13.021 | 14.445 |

An increase of 26% in followed items raised measured follow cost in both
windows; the spread at the same count shows that count is not the only
input. Both clients' frames slowed down, so this comparison cannot assign
the whole-frame penalty to following. Added objects also have native
physics, rendering and host-side sync costs. Overlap was 7.981–7.990 s.
The probe SHA-256 was `CF290DEEC7C055D87C858833D6FB117D2E34C9AD55E92B583562BF76983D1D4E`.
Cleanup at 115.1 s confirmed both clients exited, the probe was removed,
and the checked Steam, display, settings and save state was unchanged.

## Skipping writes to sleeping bodies did not help consistently

`ip-active-pair-20261202-11` used the same product and native builds with
275 identical followed items in every window of a separate surface run.
In `ABBA BAAB` order, A zeroed linear and angular velocity as before;
B skipped those two writes only if `Rigidbody2D.IsSleeping()` was true.
B skipped 5,908 of 661,290 write pairs (0.89%). Frame-weighted guest follow
means were 0.7114 ms (A) and 0.7100 ms (B). Adjacent B−A differences were
+0.0497, +0.0219, −0.0059 and −0.0722 ms; guest frame p95 deltas were
+2.963, +1.000, −0.534 and −2.062 ms. No repeatable gain was established.

All eight paired windows overlapped by 7.957–7.988 s. The runner deadline
missed the final files; both clients' complete samples were recovered from
the sandbox mirrors, but no post-sample driver read was taken. Cleanup
passed at 169.0 s. Probe SHA-256:
`89106A13F8E12AFFAB8017CB2BA8C84D1AC8F00E55EB40DA7ADE178B87960013`.
The dense A/B pilot lost a staged item and supplied no comparison. No
product change was retained or submitted for item behavior acceptance.

## Lookup and standalone classification dominate the measured calls

`ip-active-pair-20261202-12` used CUO `0.1.0+df7dd2aeba7ad4e03ea19d25a177421528467132`,
game `26666273` (native assembly SHA-256
`48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1`). Two muted
boxed IP clients rendered at 1280 × 720 with VSync 1 and stayed in one
stationary surface run at 1× speed. The host dropped the same set of 64
bandages over nearby ground for all four dense windows. They accounted for
all 64 extra guest follow targets; each resolved to a standalone object at
every dense window's end. Before and after driver reads confirmed the
shared run. Paired windows overlapped by 7.977–7.986 s.

| Guest call sites (elapsed ms per frame) | Normal, 257 targets | Dense, 321 targets |
| --- | ---: | ---: |
| World-item lookup, including its display-proxy rejection | 0.306–0.378 | 0.379–0.461 |
| Standalone classification | 0.172–0.196 | 0.219–0.243 |
| Transform and pose reads | 0.064–0.078 | 0.084–0.098 |
| Follow decision | 0.040–0.045 | 0.050–0.058 |
| Linear and angular velocity writes | 0.045–0.058 | 0.058–0.074 |
| Position and rotation writes | 0.0001–0.0002 | 0.0065–0.0078 |

Lookup and classification made up 74.9–76.2% of the time measured at those
call sites. This breakdown includes timestamp costs and omits work outside
the brackets, such as iteration and diagnostics. It does not measure the
physics engine's later simulation, GPU cost, or other threads.

| Load | Follow mean, timers off / on (ms) | Guest frame p95, off / on (ms) | Guest samples, off / on |
| --- | --- | --- | --- |
| Normal | 0.654–0.716 / 0.686–0.821 | 13.957–15.849 / 13.235–16.304 | 637, 711 / 632, 782 |
| Dense | 0.769–1.001 / 0.923–1.380 | 13.521–18.286 / 15.356–20.309 | 604, 740 / 553, 686 |

Only the inner clocks switched; both arms retained the call sites for the
probe and one outer timing scope. An empty clock bracket measured 22.922 ns
per call, equivalent to roughly 0.041 ms/frame at normal call counts and
0.053–0.054 ms/frame at dense counts, not including all hook overhead.
Adjacent timed-minus-untimed follow means rose by 0.031–0.379 ms, but host
frame p95 also varied while its inner clocks stayed off. Neither those
scope differences nor the guest frame p95 differences isolate the timer cost.
Probe SHA-256: `BBF1EBC43EAACB5553AB2723188FF2C3C2D41C373F889485397DED4F2DC267D0`.
Cleanup passed at 171.1 s; both clients exited, the probe was removed, and
the checked settings, saves, display preferences and Steam were unchanged.

## `TryGetComponent` did not make classification reliably cheaper

`ip-active-pair-20261202-13` used the same build and the same load and display
controls in a separate surface session. The guest alternated between `GetComponent`
(A) and `TryGetComponent` (B) for the body, limb, slot and parent-container
queries. Both arms kept the same live hierarchy, standing-item rules, and
Unity null checks. Inner timing was absent; the same outer follow scope ran
in both arms. The host was unmodified. All 64 staged IDs were present on
both ends in each dense window and absent in each normal window.

| Adjacent windows in run order | Guest targets | Guest follow mean A / B (ms) | Guest p95 B − A (ms) | Host p95 B − A (ms) |
| --- | ---: | ---: | ---: | ---: |
| Normal, A–B | 280 | 0.715 / 0.795 | +0.122 | +0.425 |
| Dense, B–A | 344 | 0.924 / 1.138 | +1.281 | +0.190 |
| Dense, A–B | 344 | 0.998 / 0.943 | −0.099 | +0.213 |
| Normal, B–A | 280 | 0.688 / 0.759 | +0.699 | +0.507 |

Neither ordinary pair showed a gain; the dense pairs changed sign. This
rejects the replacement as an optimization in this fixture, not as a
benchmark of all `TryGetComponent` calls. No production change was retained;
this experiment was not pickup, reappearance, or Steam acceptance.
Probe SHA-256: `16BDD3B7EE6E5AD4751A71F4BF006D76DC839B4992A3ED6C81A3AD56747B47D2`.
Before and after driver reads confirmed the shared run, and cleanup at
170.0 s confirmed both clients exited, the probe was removed, and the
checked settings, saves, display preferences and Steam were unchanged.

## The display-proxy guard costs more than the index hit

`ip-active-pair-20261202-14` used the same product and game builds and
load controls. The probe timed the lookups made by the per-frame guest
follow loop only. Before and after reads confirmed one shared run. The
four normal windows followed 268 items each; the four dense ones followed
332, including the same 64 staged identities. All 788,956 lookups in the
four timed windows hit the index and returned there without rejecting a
proxy. The registered-item and scene fallback scans each ran zero times
in those windows. This is steady-state play, not evidence that the
fallback is unnecessary during pickup, materialization or re-entry.

| Guest lookup scope (elapsed ms/frame) | Normal, 268 targets | Dense, 332 targets |
| --- | ---: | ---: |
| Whole lookup | 0.367–0.393 | 0.481–0.485 |
| Index lookup | 0.080–0.084 | 0.105–0.107 |
| Fast-path proxy rejection check | 0.264–0.285 | 0.348–0.349 |
| ↳ Own `RemoteInventoryItemId` query | 0.155–0.169 | 0.202 |
| ↳ `RemoteCloneRender` query including inactive parents | 0.086–0.093 | 0.117–0.118 |
| Fallback scans | 0 (not reached) | 0 (not reached) |

The two marker queries are nested inside the proxy scope. That scope was
about 72% of measured lookup time; it includes two inner clock brackets,
so 72% is not an uninstrumented CPU share. An empty bracket measured
26.883 ns, or about 0.036–0.045 ms/frame at the observed five brackets
per lookup. With inner clocks off, the follow loop averaged 0.636–0.706
ms at normal load and 0.778–0.859 ms at dense load. With them on, those
ranges were 0.686–0.730 and 0.958–1.093 ms. The guest whole-frame p95
changed by −2.750 to +3.371 ms in adjacent on-minus-off pairs, and the
unmodified host also varied. These differences do not isolate probe cost.
Probe SHA-256: `EF345054AEE2D5A17379025FC5FFFD5501E6381D50DB1EA348321EDA8DA29672`.
Cleanup passed at 173.7 s, including both clients, the probe and the
checked settings, saves, display preferences and Steam.

## A root-object shortcut did not produce a repeatable gain

`ip-active-pair-20261202-16` used the same builds and workload controls in
one new boxed IP session. A kept the inclusive parent query. B used the
same marker query on the object itself if it had no parent, and kept the
inclusive query otherwise. Both kept the own inventory marker check.
Inner timers were off. The fixture recorded IDs before the next window's
host-side cleanup could affect the guest read: every measured dense window
had the same 64 additions on both ends, and normal windows had none.

| Paired windows | Guest targets | Follow mean A / B (ms) | Guest frame p95 B − A (ms) | Host frame p95 B − A (ms) |
| --- | ---: | ---: | ---: | ---: |
| Normal 1 | 283 | 0.6790 / 0.6818 | +0.186 | +0.764 |
| Dense 1 | 347 | 0.8588 / 0.9194 | +2.035 | +1.072 |
| Dense 2 | 347 | 0.8763 / 0.8473 | −0.550 | −0.354 |
| Normal 2 | 283 | 0.6501 / 0.6742 | +1.901 | +1.302 |

Three pairs were slower, one was faster, and the unmodified host's frame
p95 moved in the same directions. There is no repeatable benefit to justify
adding the branch. Neither marker check nor either fallback was changed
in production. Pickup, reappearance, and the retired/inactive proxy path
were not live acceptance targets for this discarded candidate.
Probe SHA-256: `4049DDC33B4571000E6057D737C64C20A41E736D08412FC5D4245F7479A32B1C`.
Cleanup passed at 169.6 s, with both clients closed, probe removed, and
checked settings, saves, display preferences and Steam unchanged.

## Bulk materialization exercises the fallback on successive new IDs

`ip-active-pair-20261202-18` and `ip-active-pair-20261202-19` measured
separate surface runs of the same CUO `df7dd2aeb` and native `26666273`
builds. The same probe (SHA-256
`5DF5A534905164DB6D0C26B15BD238C64A823C9EE27C06471FC14FF3BC7A665A`)
recorded continuous intervals between `LateUpdate` callbacks and selected
inclusive main-thread method times. Both muted, boxed IP clients ran
windowed at 1280 × 720, VSync 1. They produced 4,464 host / 4,726 guest
frame intervals in run 18 and 3,100 host / 4,309 guest in run 19.
Per-process stopwatch offsets were checked against UTC marks; residual
spread was 0.98 and 1.42 ms. Scopes nest: do not add plugin, spawn, lookup
and scan times together. The scene scope runs from the enumeration call to
the lookup return; it includes enumeration and checking results, not just
the native call. Timing and hooks add overhead; this was not a profiler-off
comparison or a GPU, background-thread, or scheduler trace.

The host used the native factory for 64 adjacent bandages in one update;
all 64 IDs were read as standalone world items on the guest. The guest
picked up four of those IDs through unforced native pickup, roughly 0.34 s
apart. The host no longer reported those four as standalone. The host
saved, returned to menu and chose Continue while the guest remained
subscribed. Both then read the same 60 remaining world IDs, and the same
four carried IDs were restored on the guest in each run. This tests those
identities on the in-session IP route, not every inventory or Steam route.

| Action / measurement | Run 18 host / guest (ms) | Run 19 host / guest (ms) |
| --- | ---: | ---: |
| Adjacent normal play, frame p95 | 12.32 / 11.50 | 13.04 / 12.05 |
| Stable dense play after the burst, frame p95 | 14.71 / 14.50 | 16.20 / 17.01 |
| 64-drop burst, worst frame in first second | 31.55 / 168.58 | 35.13 / 231.81 |
| Four pickups, worst frame through 0.5 s after last pickup | 24.23 / 20.68 | 21.95 / 22.33 |
| Final restored item batch, its frame | 1064.03 / 991.29 | 1267.08 / 808.90 |
| Worst frame while native world generation was active | 2202.39 / 2175.45 | 1912.63 / 1633.34 |

| Same-frame evidence | Run | Scene fallback entries | Scene fallback (ms) | Whole spawn scope (ms) | Outer CUO Update (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Guest receives fresh drops | 18 | 64 | 100.76 | 143.62 | 158.45 |
| Guest receives fresh drops | 19 | 64 | 127.13 | 180.51 | 221.39 |
| Host lands restored items | 18 | 329 | 503.35 | 676.16 | 790.45 |
| Host lands restored items | 19 | 346 | 675.21 | 882.68 | 1012.73 |
| Guest lands final restored items | 18 | 329 | 527.79 | 707.29 | 782.59 |
| Guest lands final restored items | 19 | 346 | 558.66 | 741.91 | 797.07 |

In both burst frames the registered-item scan also ran 64 times. Neither
normal nor settled dense play hit the fallback on either side in these
paired windows. Pickup did exercise both fallback stages on the host (4
calls in run 18 and 3 in run 19 during the pickup window); the guest did
not, and no pickup-window frame on either side exceeded 25 ms. Run 18
also recorded a separate guest restore burst: 329 scene fallback entries,
468.67 ms there in a 683.00 ms frame. Its runtime log records two completed
generations after Continue: the first guest entry was taken out by an entry
naming another run, then it asked for re-entry and generated again. Run 19
logged only one completed guest generation after Continue. The trigger for
that difference has not been isolated. The largest generation intervals
in both runs had no fallback calls and only 0.20–3.39 ms in the outer CUO
Update scope. Native `WorldGeneration.Update` was also below 0.03 ms on
those frames; that callback is not the entire generation coroutine. The
rest of those intervals remains unattributed.

The narrow optimization target was bulk spawn/restore's repeated negative
ID lookup, not steady follow or the cost of constructing each prefab. The
baseline `SpawnWorldItem` checked `if (FindWorldItem(w.ItemId) != null)`
before adoption or creation. The sampled CUO log windows had 28 host / 32 guest warnings in
run 18 and 25 host / 20 guest in run 19, with no error or fatal rows in
those windows. These probes did not judge screen output. Both runs verified
cleanup at 105.9 and 106.0 s; clients closed, probe removed, and checked
Steam, user saves, settings and display unchanged.

### Batch-scoped landing lookup

[`SpawnWorldItem`](../../src/CasualtiesUnknownOnline.GameAdapter/Items/RemoteItemSceneOps.cs)
now calls `WorldItemLandingLookup.Contains(w.ItemId)` after retiring any
standing copy, before the same adoption and materialization code. The first
index miss uses the old lookup. On the second, the guard collects candidates
from the registered list and scene once for the synchronous service pump or
reconcile call. It checks the live index first every time, rechecks a captured
candidate's current identity, liveness and proxy status, and discards the
snapshot on scope exit, world change or ID displacement. The single-item
lookup used by pickup and other callers is unchanged.

Three isolated boxed IP runs used the same `df7dd2aeba7ad4e03ea19d25a177421528467132`
base and game `26666273` at 1280 × 720, VSync 1. Trial 22 was unchanged;
trials 21 and 23 used the production lookup source linked into a test-only
probe, with Harmony substituting the landing guard and adding the same
scopes and displacement callback. The probe did not replace the deployed
plugin. Trials 21/22 used probe SHA-256
`7CFCDD49F2F9CA3D34127811152B671CC45D02AFB0584A0670374460C8632A74`;
trial 23 added fixture checks, SHA-256
`2D97A437670CC7588276C2480704CA920CFB25769A059155C05CE7403832429B`.

| Frame | Run | Spawn calls | Full scene enumerations | Scan/capture time (ms) | Spawn time (ms) | Whole frame (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Guest receives 64 new drops | 22, unchanged | 64 | 64 | 149.10 | 208.83 | 247.74 |
| Guest receives 64 new drops | 21, batch | 64 | 2 | 4.28 | 33.65 | 55.24 |
| Guest receives 64 new drops | 23, batch | 64 | 2 | 4.20 | 42.34 | 70.94 |
| Host lands restored items | 22, unchanged | 324 | 324 | 531.29 | 701.21 | 1029.05 |
| Host lands restored items | 21, batch | 305 | 2 | 4.88 | 131.18 | 544.66 |
| Host lands restored items | 23, batch | 333 | 2 | 4.26 | 122.18 | 562.88 |
| Guest lands final restored items | 22, unchanged | 324 | 324 | 507.75 | 668.02 | 725.15 |
| Guest lands final restored items | 21, batch | 305 | 2 | 3.36 | 88.72 | 130.46 |
| Guest lands final restored items | 23, batch | 333 | 2 | 4.25 | 125.20 | 415.82 |

The batch scan scope includes the candidate build from both sources in
addition to the first old scan, so these are not pure native enumeration
times. Different worlds and other work move whole-frame readings: this is
not a steady-FPS claim. The guest final landing in trial 22 occurred after
the entry-edge window; the table identifies it by its per-frame spawn and
scan counters, not by the window peak. Trial 23 also recorded an earlier
333-row guest landing: two enumerations, 3.18 ms scan/capture in a 164.33 ms
frame.

Each trial verified all 64 world IDs, four unforced guest pickups, and the
same four carried IDs on the guest plus the same 60 standalone IDs on both
sides after Continue.
Host reconciliation adopted 186 (trial 21) and 267 (trial 23) generated
objects with zero refused rows. Before timing, both clients in trial 23
also verified a miss, a same-batch stamp, a zeroed ID, an inactive display
proxy, and a displaced scene-only copy through deactivation/reactivation.
There were no error/fatal rows other than the offline boxes' Steam startup
errors; this tests IP, not Steam. All three runs closed both test clients
and removed the probe, with checked save/settings/display and Steam state
unchanged. The 1.84–2.40 s generation intervals in the batch runs remain:
on the worst frames CUO Update was only 0.24–6.15 ms. This change does not
attribute those intervals to any native coroutine, the renderer, or Mono.
