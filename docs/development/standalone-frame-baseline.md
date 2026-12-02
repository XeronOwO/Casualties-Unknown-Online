# Standalone frame baseline

Use this record to distinguish loader cost from CUO cost in an offline client.
For live replication and session aging, see the [runtime frame baseline](runtime-frame-baseline.md#ten-minute-surface-ip-direct-session).

Both comparisons used isolated copies of game build `26666273` (Unity
`2022.3.62f3`, native managed assembly SHA-256
`48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1`),
BepInEx `5.4.23.4` where present, and CUO Debug
`0.1.0+7c42dcabc3b09efab7a9735a29e0bc2d47989e5c` where present. Each window
was D3D11 at 1280 × 720, with no online session and no foreground activation.
Timing came from external DXGI ETW: intervals between successful non-test
Present submissions of the owned process on a single swap chain. These are
frame submissions, not frames shown by the display. All ten 12-second traces
had zero reported event or buffer losses and no unmatched Present endpoints.
No sample recorded a frame interval of 33.3 ms or longer.

## Three-way control: startup warning screen

`menu-sweep-02` ran a fresh process for each row, in forward and reverse order.
Vanilla had no Doorstop or BepInEx; the loader control loaded zero plugins;
the CUO condition loaded only CUO (no acceptance channel, HotRepl or mods).
VSync was on (Present interval 1). The before/after frames show the same
native warning screen, plus CUO's closed Online UI entry when loaded. The
screen is a light, paced control, not an estimate of gameplay headroom.

| Order | Successful submissions | Mean (ms) | p95 (ms) | p99 (ms) |
| --- | ---: | ---: | ---: | ---: |
| Vanilla | 3600 | 3.3342 | 4.0343 | 4.6483 |
| BepInEx | 3599 | 3.3346 | 4.0584 | 4.4860 |
| CUO | 3600 | 3.3344 | 4.1537 | 4.6642 |
| CUO | 3600 | 3.3352 | 4.2645 | 4.8017 |
| BepInEx | 3602 | 3.3337 | 4.1374 | 4.6879 |
| Vanilla | 3603 | 3.3345 | 4.0980 | 4.6705 |

Mean cadence was effectively identical at this pacing. That does not establish
zero loader or CUO cost: submission intervals leave headroom up to the pace.
A pilot posted a left-click only to the owned, non-activated vanilla window;
the client was still on the warning ten seconds later. That did not establish
an unattended native entry path. No foreground or physical input was taken
over. There is no pure-vanilla in-world row in this record.

## Uncapped in-world control: Basic Training

`solo-sweep-01` used BepInEx and the same acceptance-only fixture in both
conditions (fixture SHA-256
`E029A1E315F33A0114197A77612251888B85EBEFA539D23248559875CA579042`).
It invoked the native tutorial and course entry, seeded the native random
state at world Awake, muted the scratch client and disabled VSync and the
frame cap in memory. The character stood at the first movement prompt at
1× game speed. Both conditions reported the same Unity focus state, camera
zoom 22.5 and local terrain hash (97 × 97 cells around the character). Full
terrain hashes differed between conditions, as did native item counts
(3 without CUO, 4 with it) and active object counts (784–786 vs. 790–792).
Both had no animals. The fixture did not time any individual game method.

| Order | Successful submissions | Mean (ms) | p95 (ms) | p99 (ms) |
| --- | ---: | ---: | ---: | ---: |
| BepInEx + fixture | 4608 | 2.6064 | 3.5039 | 4.2268 |
| BepInEx + fixture + CUO | 3866 | 3.1048 | 4.0151 | 5.0824 |
| BepInEx + fixture + CUO | 3964 | 3.0274 | 3.9034 | 4.8808 |
| BepInEx + fixture | 4341 | 2.7646 | 3.6160 | 4.2664 |

Adding CUO was associated with 0.26–0.50 ms longer mean intervals in the
adjacent comparisons. An earlier run with the course picker still open
showed the same direction (2.8262 vs. 3.3125 ms), but is a different workload.
The result warrants profiling inside CUO; it is not a measurement of a
particular hook, an estimate of loader cost in-world, or a prediction for
combat, a large map, a live session or another device. The tested clients all
exited; checked native saves, settings, display preferences and Steam
processes were unchanged.

## Main-thread attribution in the same tutorial

`solo-scopes-01` reran the CUO condition four times with collection off / on /
on / off, using fixture SHA-256
`9CCACCED45FCFDCB4830BCA9DFD559BB311E97638498E69C226C2AD3003B305F`.
Both timing-on runs added entry/exit hooks without suppressing any game or CUO
method. All four runs started with identical full and local terrain hashes,
4 native items, 0 animals, 791 active objects, and the character at
`(0, 0.615)` with zoom 22.5. These are CUO-only controls, not another
loader-versus-CUO comparison.

| Interval (ms) | Off 1 | On 1 | On 2 | Off 2 |
| --- | ---: | ---: | ---: | ---: |
| DXGI mean | 3.2571 | 2.8573 | 2.8841 | 2.8853 |
| DXGI p95 | 4.5854 | 3.9222 | 3.9180 | 3.8430 |
| DXGI p99 | 6.2764 | 5.1340 | 4.8422 | 4.6440 |

The four 12-second traces had no event loss, unmatched endpoints or intervals
of 33.3 ms or longer. The first timing-off mean was 0.372 ms higher than the
last despite matching the recorded scene. The two timing-on means were close
to the last timing-off run; this does not independently estimate hook overhead
or establish why the first run was slower.

| Inclusive elapsed time (ms per Unity frame) | On 1 | On 2 |
| --- | ---: | ---: |
| `PluginHost.Update` | 0.1610 | 0.1662 |
| ↳ Adapter frame pump | 0.0764 | 0.0772 |
| ↳ Online UI update | 0.0601 | 0.0639 |
| ↳ ↳ Build the frame context | 0.0033 | 0.0046 |
| ↳ ↳ Build and push the surface frame | 0.0390 | 0.0412 |
| ↳ ↳ ↳ Apply the native surface frame | 0.0293 | 0.0307 |
| `PluginHost.LateUpdate` | 0.0031 | 0.0034 |
| `PluginHost.OnGUI` (two calls per frame) | 0.0304 | 0.0332 |

The three top-level callbacks took about 0.19–0.20 ms per frame across 4352
and 4288 frames. Nested rows are already included in their parents. The
scopes time elapsed main-thread work, including any waits inside the calls;
they do not include CUO patches invoked by the game outside these callbacks,
native UI rendering, GPU work, or collector time outside the scopes. The
findings establish a small recurring CUO CPU-side cost but do not isolate an
unnecessary operation or reproduce enough of the earlier whole-frame delta
to justify a product change. All four clients exited; checked native saves,
settings, display preferences and Steam processes were unchanged.
