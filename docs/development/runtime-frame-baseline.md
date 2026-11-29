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
