# Runtime frame baseline

This record accompanies the [release adaptation audit](release-baseline-audit.md).

Game build `26666273` and Unity `2022.3.62f3` ran as a single focused client in a fresh
surface run with an isolated save root. The process used borderless fullscreen at the
display's 2560 × 1600 native resolution. VSync and the frame cap were disabled for the
sample. A HotRepl PlayerLoop callback discarded 240 warm-up frames and read Unity's
unscaled frame delta through the next 1,500 frames.

`perf-native-20261130-02` measured a 7.680 ms mean, 9.290 ms p95 and 11.618 ms p99 on
`0.1.0+4fbc1905e99c30877adf6bd5d15ef5ccae51d545`. CUO latency instrumentation on the same
session placed the adapter frame pump at roughly 2.6 ms per frame, about 1.3 ms in enemy sync.
HotRepl method scopes in `perf-native-20261130-04` measured 1.176 ms in the enemy scene search
and 1.332 ms in the guest menu guard per call. There were 1,873 active buildings, 46 bound
animals and zero run-entry buttons in the loaded world. In 28 interleaved comparisons, sorting
only the animal subset preserved the full result order and reduced the native search from
1.099 ms to 0.586 ms.

`c073404bc` sorts the animal subset by instance ID after an unsorted scene search and
scans run-entry buttons only while the menu can exist. `perf-native-20261130-05` used
`0.1.0+c073404bcae7ca5528f9c0459aa72be008fe6ca8`. The same process compared the candidate
with temporary Harmony shims that restored the former scans. The body stayed at the same
position for all samples and the device mode remained focused fullscreen.

| Window | Mean (ms) | p95 (ms) | p99 (ms) | Frames ≥ 33.3 ms |
| --- | ---: | ---: | ---: | ---: |
| Candidate 1 | 6.096 | 7.097 | 9.517 | 0 |
| Former scans 1 | 7.602 | 8.574 | 11.354 | 3 |
| Former scans 2 | 7.622 | 8.777 | 10.388 | 6 |
| Candidate 2 | 6.210 | 7.703 | 10.605 | 1 |

The mean improved from 7.612 ms to 6.153 ms, equivalent to about 131 to 163 FPS in this
stationary single-client scene. Tail delays still appeared and the p99 ranges overlapped.
The benchmark client exited and the game's display and audio settings matched the
pre-launch snapshot. The benchmark did not compare a multiplayer host or trace GPU stalls.

`perf-roster-tracked-20261130-04` used `0.1.0+8b3c2815f27ad95f49b9065f0ddc2628034d5631`
to compare the per-frame scene union with the tracked set, in one 2560 × 1600
session using the same sampling procedure. Both paths were measured through a
temporary Harmony shim. All eight roster reads found 36 active animals and zero
missing from tracking. The body held the same position in all four windows.

| Window | Mean (ms) | p95 (ms) | p99 (ms) | Frames ≥ 33.3 ms |
| --- | ---: | ---: | ---: | ---: |
| Scene union 1 | 6.381 | 7.680 | 10.754 | 2 |
| Tracked set 1 | 5.060 | 5.937 | 8.774 | 1 |
| Tracked set 2 | 5.013 | 6.015 | 9.205 | 2 |
| Scene union 2 | 6.108 | 6.918 | 12.393 | 3 |

The scene-union mean was 6.245 ms (about 160 FPS). The tracked-set mean was
5.037 ms (about 199 FPS), a frame-time reduction of 19.3% in this scene.
Generation, archive restore and guest adoption still scan the scene. The
sampling client exited and restored desktop settings.

## Single-client host at native resolution

`runtime-profile-20261130-01/native-host-04` used Debug
`0.1.0+6283feb8aee0e7d0188975133afe2d8eaa3aed91` on game `26666273`.
A copied install in a sandbox ran a fresh surface world as the only client
in an IP-direct session. The RTX 5070 Laptop GPU drove the active panel in
2560 × 1600 borderless fullscreen at 300 Hz. VSync was on, the application
frame cap was off and audio was muted. Unity reported focus, rendering and
1× game speed throughout each measured window.

A temporary BepInEx probe timed consecutive `LateUpdate` calls with a
monotonic clock. Each window sampled 600 frames after a 90-frame warmup.
Only the middle window used Harmony method timers. The two surrounding
windows show frame cadence without the method timers.

| Window | FPS | Mean (ms) | p50 (ms) | p95 (ms) | p99 (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Before | 102.1 | 9.793 | 9.667 | 11.359 | 13.186 |
| With method timers | 102.2 | 9.789 | 9.608 | 11.603 | 13.531 |
| After | 105.6 | 9.468 | 9.379 | 11.199 | 12.878 |

Method timers also ran during the middle warmup, so the table divides
their inclusive totals by the 691 observed adapter ticks. Parent and child
methods overlap. These are selected main-thread methods. Engine rendering,
physics, the GPU and guest-side work need separate measurements.

| Sampled CPU path | Mean per observed tick (ms) |
| --- | ---: |
| CUO plugin `Update` | 2.343 |
| CUO adapter `FrameTick.Run` | 2.189 |
| CUO enemy synchronization | 0.403 |
| Native item updates | 0.284 |
| Native body `Update` | 0.160 |
| Native camera `Update` | 0.142 |
| Native chunk updates | 0.077 |

The run lasted 50.2 s through cleanup. The isolated process exited and the
desktop display preferences and native save and settings hashes matched
their pre-launch values. The solo and host frame rates above use different
VSync settings and scene instances. Compare code changes within one process
and scene where possible. When the desktop is in use, announce the display
switch in advance. Prepare the world in a background window before switching.

## Host spider scene search

`runtime-profile-20261130-01/windowed-domains-01` repeated the surface host
sample on the same artifact, in a 1280 × 720 window. The timed adapter
pump averaged 2.117 ms per observed tick. `EnemyCombatDirector.Update`
accounted for 1.580 ms of that time, ahead of enemy synchronization at
0.368 ms. The director used Unity's sorted search for every `SpiderHandler`
in the scene on every host frame. Bite arbitration already required a
bound enemy identity.

`2c5f98b3b` indexes spiders at host bind and restore time, drops them with
their enemy binding and preserves active filtering and instance-ID order.
`runtime-profile-20261130-01/spider-scan-comparison-02` ran Debug
`0.1.0+2c5f98b3b9217882adbe14ce41266cf00fe3c4f8` in the same windowed mode.
An opt-in Harmony probe restored only the previous Unity search in the
middle windows. The same candidate bite logic ran throughout. The host
body stayed in place and all four windows sampled 850 frames.

| Window | Mean (ms) | p95 (ms) | p99 (ms) |
| --- | ---: | ---: | ---: |
| Candidate 1 | 7.899 | 10.200 | 12.740 |
| With scene search 1 | 9.365 | 12.305 | 15.458 |
| With scene search 2 | 9.232 | 11.919 | 14.838 |
| Candidate 2 | 7.843 | 10.460 | 12.751 |

Restoring the search cost 1.43 ms per frame on average. Removing it reduced
mean frame time by 15.4%, from 9.299 to 7.871 ms, equivalent to about 108
to 127 FPS in this scene. The search and the index agreed on all 68 active
spiders. A separate native cave tick bound on spawn, stayed bound while
inactive, announced a bite after reactivation and lost its binding when
destroyed. Both runs reported the expected two Steam initialization errors
from the offline sandbox. The benchmark client exited and native save hashes
and display preferences matched the pre-launch snapshot.

`spider-two-client-02` ran the same build on a copied IP-direct pair. Both
clients entered the same world and bound a new cave tick under the same
enemy ID. With the guest outside the bite radius, the host announced bite
sequence 1 and the guest judged a local miss 11 ms later in the two local
logs. The check reached its verdict in 42.7 s. Both clients verified all
315 patch contracts and exited. The guest's match-hint warnings appeared
after the host disconnected during cleanup. Both clients recorded the
expected offline Steam initialization errors.

## Concurrent IP host and guest

`runtime-profile-20261130-01/ip-host-and-guest-baseline-01` sampled both
clients on Debug `0.1.0+7bf665e6a2b8234a88702dc2033bf73abebe9c3c`, game
`26666273`. They shared the same stationary surface run at 1280 × 720, with
VSync on, audio muted and both players rendering. The probe took 600 frames
per client in each of three windows and timed methods in the middle window.

| Client | FPS before / timed / after | Timed p50 (ms) | Timed p95 (ms) | Timed p99 (ms) |
| --- | ---: | ---: | ---: | ---: |
| Host | 109.7 / 109.2 / 111.3 | 8.901 | 11.609 | 14.374 |
| Guest | 115.2 / 116.0 / 116.5 | 8.423 | 10.113 | 13.301 |

| Inclusive CPU method | Host mean (ms/frame) | Guest mean (ms/frame) |
| --- | ---: | ---: |
| CUO plugin `Update` | 0.950 | 0.922 |
| CUO adapter `FrameTick.Run` | 0.743 | 0.700 |
| Enemy synchronization | 0.411 | 0.005 |
| Enemy combat director | 0.077 | 0.001 |
| Host item position authority | 0.027 | — |
| Guest item position follow | — | 0.577 |
| Native item updates | 0.327 | 0.228 |
| Remote player renderer | 0.013 | 0.014 |
| Host remote vitals driver | 0.039 | — |
| IP transport poll | 0.020 | 0.071 |

Host enemy capture and guest world-item follow led the adapter methods in
this scene. The guest transport had one 8.072 ms poll and its mean was
0.071 ms. Those values describe one stationary IP pair. Multiplayer action
bursts, Steam transport, joining and GPU contention need their own samples.

After the frame samples, both clients indexed the same newly spawned cave
tick. The host announced bite sequence 1 and the guest judged a miss 10 ms
later. The sample and this check reached a verdict in 59.2 s. Both processes
exited and native save and settings hashes matched their pre-launch values.

## Guest world-item lookup and classification

`runtime-profile-20261130-01/ip-guest-follow-detail-01` sampled about 281
followed items per guest frame. With nested method timers enabled on
`7bf665e6a`, indexed item lookup took 0.233 ms per frame, display-proxy
checks 0.194 ms and standalone classification 0.286 ms. These inclusive
measurements overlap and include timer overhead. They locate the work
inside the frame pump.

`003f7958a` caches the indexed item's native component, walks the standalone
hierarchy once and takes one position reading per item. `03a8bfe4e` keeps
the cached hit to one Unity null check. The move thresholds, display-proxy
filter and fallback lookup use the same rules.

`ip-guest-follow-ab-02` ran Debug
`0.1.0+03a8bfe4eb70ee36a5cdc0e0330f8e8003071665` on game `26666273`.
In the same IP world, temporary Harmony prefixes restored the former
component lookup and double hierarchy pass for the middle two windows.
The updated position reads and physics decisions ran in all four windows.

| Window | Samples | Mean frame (ms) | p95 frame (ms) | Guest follow CPU (ms/frame) |
| --- | ---: | ---: | ---: | ---: |
| Candidate 1 | 900 | 8.242 | 9.853 | 0.460 |
| Former queries 1 | 900 | 8.208 | 9.713 | 0.481 |
| Former queries 2 | 900 | 8.247 | 9.682 | 0.481 |
| Candidate 2 | 900 | 8.181 | 9.528 | 0.455 |

The restored queries added about 0.024 ms per frame to the follow pump, or
5% of its measured cost. Whole-frame time stayed within the sample's spread.
After removing the temporary prefixes, the same pair passed `give-item`
in 9.8 s and `give-container-sound` in 6.6 s. The tests covered a native
world drop, pickup into a player's slot, refusal when the inventory is full,
and delivery of a dropped bandage into the recipient's bag. Both clients
verified 315 patch contracts. The case windows recorded zero errors.

## Host enemy capture in a shared world

`ip-host-capture-detail-01` sampled Debug `0.1.0+1dae6011f22e7a2a6d33030cd317708a6f64d21d`
on game build `26666273`. Two muted IP clients rendered the same stationary surface
world at 1280 × 720 with VSync enabled. Each client reported 600 frames per window
before, during and after the method timers. The host captured 81 enemies per frame.

| Inclusive host CPU method | Mean (ms/frame) |
| --- | ---: |
| Adapter frame pump | 0.846 |
| Host enemy capture and publication | 0.530 |
| Native state capture | 0.442 |
| Runtime publication | 0.051 |
| Kernel roster projection | 0.038 |
| Prune dead bindings | 0.013 |

The timers include nested calls and overhead. With the timers off, the host ran
at 113.9 and 115.9 FPS in the two windows. The guest ran at 115.4 and 117.6 FPS.
Native reads account for most of the observed host capture cost. Both clients
exited and the desktop display preferences, native saves and settings matched.
