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

## Both players moving in one IP-direct world

`ip-active-pair-20261202-04` sampled CUO `0.1.0+df7dd2aeba7ad4e03ea19d25a177421528467132`
on game build `26666273` (Unity `2022.3.62f3`). Both clients ran in isolated
sandboxes in one surface-layer session, windowed at 1280 × 720, VSync 1,
no explicit frame cap and muted audio. Both reported Unity focus on every
sampled frame; that flag does not establish Windows foreground ownership.

A temporary acceptance-only probe measured real time between consecutive
`LateUpdate` calls. A shared UTC start aligned the windows; each client used
its own monotonic clock for intervals. The order was idle, move, move, idle,
with 1.5 s of settling per phase and 7.973–7.990 s of overlap per window.
In the two movement windows, both clients held native left/right input and
reversed direction every 2 s, starting in opposite directions between
windows. Both showed horizontal movement input on every sampled movement
frame. Their local bodies traveled 51–100 world units per window, and each
recorded about 50–99 units of remote-body travel. Idle local and remote travel
stayed at or below 0.012 units. Both stayed in the same run at 1× game speed;
Unity marked every sampled frame for rendering.

| Role | Window | Frames | Mean (ms) | p95 (ms) | p99 (ms) | Frames ≥ 33.3 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Host | Idle 1 | 479 | 16.690 | 21.732 | 28.561 | 2 |
| Host | Move 1 | 450 | 17.717 | 23.239 | 34.280 | 5 |
| Host | Move 2 | 457 | 17.476 | 21.879 | 31.358 | 3 |
| Host | Idle 2 | 474 | 16.858 | 21.250 | 28.051 | 2 |
| Guest | Idle 1 | 576 | 13.846 | 18.305 | 23.224 | 1 |
| Guest | Move 1 | 536 | 14.906 | 19.016 | 28.071 | 4 |
| Guest | Move 2 | 543 | 14.729 | 18.960 | 23.858 | 0 |
| Guest | Idle 2 | 557 | 14.351 | 17.810 | 20.748 | 0 |

Frame-weighted means rose from 16.774 to 17.596 ms on the host (+0.822 ms,
4.9%) and from 14.094 to 14.817 ms on the guest (+0.723 ms, 5.1%). The first
movement window had the slowest tail on both clients and larger vertical
excursions than the second; the movement windows are not identical routes.
This measures the whole frame interval, including native simulation, rendering
and pacing, not the CPU cost of a CUO subsystem. It does not separate host
role from the two clients' scene and presentation differences. Keep the
current sync cadence: this sample does not identify a subsystem to optimize.
For a persistent slowdown, reproduce it during combat or dense shared-item
activity and measure CPU scopes alongside frame times. Steam and more than
two clients were not sampled here.

The run took 96.9 s through cleanup. Both clients exited, the temporary
probe was removed, and the checked native settings/saves, desktop display
preferences and Steam process identities matched the pre-run snapshots.

## Main-thread hotspots during active play

`ip-active-pair-20261202-06` used the same product and native builds and
window settings, in a separate two-client surface run. It timed selected
methods on each main thread over eight synchronized windows: two each for
idle and movement, with and without method timing. Each window had
7.980–7.991 s of overlap. Both bodies moved during the movement windows;
both clients stayed in their original run at 1× speed. The methods were
hooked in both conditions, with collection disabled in the off windows.

| Inclusive method time (ms/frame) | Host idle | Host moving | Guest idle | Guest moving |
| --- | ---: | ---: | ---: | ---: |
| Native `Body.Update` | 0.180 | 0.191 | 0.191 | 0.198 |
| Native `Body.FixedUpdate` | 0.015 | 0.024 | 0.019 | 0.028 |
| Native `WorldGeneration.Update` | 0.014 | 0.014 | 0.016 | 0.016 |
| Native `PlayerCamera.Update` | 0.176 | 0.180 | 0.186 | 0.173 |
| CUO adapter frame pump | 0.857 | 0.847 | 0.728 | 0.688 |
| CUO enemy sync | 0.445 | 0.439 | 0.007 | 0.006 |
| CUO enemy combat | 0.075 | 0.079 | 0.001 | 0.001 |
| CUO remote players | 0.016 | 0.015 | 0.016 | 0.016 |
| CUO item authority | 0.064 | 0.065 | — | — |
| CUO item follow | — | — | 0.569 | 0.553 |
| CUO item custody | 0.024 | 0.023 | 0.025 | 0.024 |
| CUO fluid sync | 0.014 | 0.020 | 0.003 | 0.003 |
| CUO world time | 0.008 | 0.008 | 0.004 | 0.004 |
| Whole frame, timing off | 10.740 | 10.358 | 10.498 | 10.152 |
| Whole frame, timing on | 10.249 | 10.288 | 10.088 | 9.931 |

Enemy sync accounted for about 52% of the measured host adapter time;
guest item follow accounted for 78–80% of the guest adapter time. Neither
hotspot grew during movement. These rows include nested calls and must not
be summed. The timed regions measure elapsed main-thread time, not sampled
CPU cycles. The whole-frame deltas between timing modes changed sign
between the two pilot runs; they do not isolate timer overhead or reproduce
the earlier movement penalty. The remaining frame interval is not accounted
for: native engine, GPU, other threads and pacing were not measured here.

The [BepInEx tools guide](https://docs.bepinex.dev/articles/dev_guide/dev_tools.html)
links the [Simple Mono Profiler](https://github.com/BepInEx/BepInEx.Debug#simple-mono-profiler).
It exports method totals and call counts to CSV and runs continuously, so
use it on a disposable copy for hotspot discovery, not for frame-time
baselines. This run used targeted scopes instead. It took 131.6 s through
cleanup, removed the probe, and verified both clients exited and the
checked saves, settings, display preferences and Steam were unchanged.
The probe SHA-256 was `31F0D0654E97DCA127B6C516780DEA94440496E42CA6AB3AD880DF1432D9ECE6`.

### Reusing enemy components did not show a repeatable gain

`ip-active-pair-20261202-07` used the same product and native builds in a
separate boxed IP-direct surface session. The temporary probe (SHA-256
`1F8B75B9513C6AC5C846FBB7AA09181C953563537201B1B13C10629EDB095928`)
switched between the original stun read (A) and reusing the spider and
crystal components already resolved by `EnemyStateCapture.Capture` (B).
It kept spider precedence and the original crystal field read. Both
clients stayed idle in the same world at 1× speed; both branches used
identical profiling scopes. Eight windows ran in `ABBA BAAB` order and
overlapped by 7.959–7.991 s each. Adjacent-window differences below are
always B minus A; overall means are weighted by frame count.

| Elapsed time (ms/frame) | A | B | B − A across adjacent pairs |
| --- | ---: | ---: | --- |
| Host enemy roster capture | 0.5759 | 0.5692 | +0.0266, −0.0471, +0.0147, −0.0172 |
| Host enemy sync | 0.5829 | 0.5763 | +0.0268, −0.0473, +0.0151, −0.0170 |
| Host adapter frame pump | 1.0702 | 1.0734 | +0.0465, −0.1196, +0.0401, +0.0517 |
| Host whole frame | 12.750 | 12.963 | +0.327, −0.210, +0.487, +0.292 |
| Guest whole frame | 12.223 | 12.537 | +0.438, −0.112, +0.404, +0.546 |

Capture dominated the host's enemy sync scope in this run. The roughly
0.007 ms/frame drop in its average was smaller than the adjacent-window
variation and changed sign. Neither whole-frame result isolates the
variant from shared load. This test did not exercise combat, dense enemy
populations or Steam transport. No product change was kept and no new
release acceptance is claimed. Cleanup at 141.1 s confirmed the probe
was removed, both clients exited and the checked user state was unchanged.

## Ten-minute surface IP-direct session

`pair-soak-01` used game `26666273` and Debug
`0.1.0+7c42dcabc3b09efab7a9735a29e0bc2d47989e5c`, with two isolated clients
at 1280 × 720 windowed, VSync 1, no explicit cap, muted and at 1× game
speed. An acceptance-only probe (SHA-256 `E397A32F81FE9684388F135D7E563447969550507AD079BEB33360EB44E6F6EE`)
timed consecutive `LateUpdate` calls. Before each sample both clients stood
within 0.4 world units of the same initial surface position. They ran the
same 12-second left/right input pattern and discarded the first two seconds.
Between samples they alternated movement and the host spawned seven bandages
per interval through the native item factory. The two clients stayed in the
same run. From the first census, samples began after roughly 0, 320 and 639 s.

| Role / window | Frames | Mean / p95 / p99 (ms) | Frames ≥33.3 / ≥50 ms | Travel (units) | Private / working set (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Host early | 745 | 13.408 / 16.966 / 22.761 | 3 / 3 | 104.2 | 1636.0 / 1378.1 |
| Host middle | 832 | 12.002 / 17.729 / 24.251 | 5 / 0 | 103.0 | 1628.7 / 1382.8 |
| Host late | 820 | 12.187 / 17.457 / 25.074 | 3 / 1 | 113.7 | 1662.7 / 1388.5 |
| Guest early | 767 | 12.959 / 16.492 / 20.769 | 1 / 1 | 106.7 | 1596.7 / 1340.9 |
| Guest middle | 830 | 12.035 / 17.360 / 24.251 | 0 / 0 | 127.6 | 1595.3 / 1351.2 |
| Guest late | 818 | 12.225 / 17.252 / 24.232 | 3 / 1 | 139.7 | 1594.3 / 1350.2 |

Both clients counted 274 → 309 → 305 native items and 271 → 306 → 302
tracked world items. Each counted 81 native animals and 81 enemy table entries
throughout, no runtime entities or pending entity reports, and 6141–6162
active objects. The mean did not worsen from the first window to the last;
p99 was higher on both clients, but the count of ≥50 ms frames did not rise.
The host's private bytes ended 26.7 MiB higher, the guest's 2.4 MiB lower;
three process readings do not identify retained objects or establish a leak.
The same input produced different travel distances, so this is not an identical
simulation load. It does not rule out degradation over hours, in combat, after
layer changes or on Steam. There were two Steam startup errors per side, no
in-world errors, and 9 host / 101 guest warnings across the log. Both clients
exited after 715.0 s; the probe was removed and checked native files, display
preferences and Steam processes were unchanged. No performance patch follows
from these windows alone. See the [standalone frame baseline](standalone-frame-baseline.md)
for the three-way startup control and the uncapped tutorial comparison.

## Guest item follow under a denser drop load

See [guest item follow under load](guest-item-follow-profile.md) for the
same-world density comparison, native write experiment, and call-site
breakdown for lookup, classification, decisions and corrections.
