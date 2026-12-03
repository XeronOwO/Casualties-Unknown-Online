# Standalone frame baseline

Use this record to distinguish loader cost from CUO cost in an offline client.
For the paired session measurements, see [frame timing as an IP-direct session ages](session-aging-baseline.md).

All measurements used isolated copies of game build `26666273` (Unity
`2022.3.62f3`, native managed assembly SHA-256
`48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1`),
BepInEx `5.4.23.4` where present, and CUO Debug
`0.1.0+7c42dcabc3b09efab7a9735a29e0bc2d47989e5c` where present. Each window
was D3D11 at 1280 × 720, with no online session and no foreground activation.
The normal-run section uses Unity frame-loop intervals and a separate external
DXGI ETW comparison. DXGI measures intervals between successful non-test Present
submissions of the owned process on a single swap chain, not frames shown by
the display. The startup and tutorial controls also use DXGI; their fourteen
12-second traces had zero reported event or buffer losses, no unmatched
Present endpoints and no interval ≥33.3 ms. Do not pool Unity and DXGI series.

## Normal run: matched surface terrain, idle and moving

`solo-surfacesweep-01` used four fresh processes in loader / CUO / CUO / loader
order. Every process loaded the same local fixture (SHA-256
`6D5A292B2C06071BE1F09F9FD85D0622D0F368C1ABA4BFF5A32FB8B5263218D9`);
only the CUO rows loaded the mod. The fixture starts the game's own
`paradise` run, answers the training-completion check without writing player
preferences, and supplies a repeatable random stream for each generation
iterator. That control changes generation setup in both conditions; neither
condition is stock. It mutes the client and disables VSync and the frame cap
in memory. The samples run at 1×, with zoom 22.5, first idle at the drop capsule
then alternating native horizontal movement every 1.75 s. The sampler reads
monotonic time between consecutive Unity `LateUpdate` callbacks. Each window
covered 14.987–14.994 s after settling; all four reported Unity focus without
taking the OS foreground.

All four generated the same 1024 × 1024 terrain (SHA-256
`3D3384447647791CE45FB87215691BBA9C9850AAEE611E875C51DB276B52221C`)
and started at `(0, 502.615)` with the same 97 × 97 local terrain. Every
movement window reached x from −8.09 to 34.09 and ended within 1.25 world
units of the others, but total travel varied (145.51–156.46 units) and one endpoint
had a different local terrain hash. Each world held 49 animals, but 364–374
native items and 5757–5773 active objects at the sample readbacks. Nearby
counts were 5–6 items / no animals at idle, and 8–11 items / 0–1 animals at
movement end. Matching terrain and input is not matching the entire workload.

| Order | Window | Intervals | Mean (ms) | p95 (ms) | p99 (ms) | ≥33.3 / ≥50 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| BepInEx + fixture | Idle | 2094 | 7.1585 | 8.9221 | 10.3583 | 0 / 0 |
| BepInEx + fixture | Move | 2081 | 7.2053 | 8.8168 | 9.7057 | 0 / 0 |
| BepInEx + fixture + CUO | Idle | 1904 | 7.8714 | 10.4474 | 12.8113 | 0 / 0 |
| BepInEx + fixture + CUO | Move | 1764 | 8.4975 | 10.8612 | 12.7776 | 0 / 0 |
| BepInEx + fixture + CUO | Idle | 1839 | 8.1503 | 10.3263 | 11.6886 | 0 / 0 |
| BepInEx + fixture + CUO | Move | 1788 | 8.3843 | 10.5994 | 12.3485 | 0 / 0 |
| BepInEx + fixture | Idle | 2070 | 7.2434 | 8.8903 | 9.9904 | 0 / 0 |
| BepInEx + fixture | Move | 2009 | 7.4623 | 9.3421 | 11.2444 | 0 / 0 |

Adding CUO was associated with **+0.71 to +0.91 ms idle** and **+0.92 to
+1.29 ms moving** in adjacent forward and reverse trials. An earlier
same-terrain pilot (`solo-surfacepilot-06`, one pair of 10-second windows)
had the same direction: +0.99 ms idle and +1.20 ms moving. Two earlier pilots
had different terrain and routes across conditions; the 17 intervals ≥33.3 ms
(10 ≥50 ms) on one CUO idle window did not recur in the matched-terrain sweep
and do not establish a CUO spike. These are normal surface gameplay readings,
not a pure-vanilla or loader-cost baseline and not evidence for deeper layers
or combat. No individual operation is implicated by the whole-frame delta.
All four sweep clients exited; checked native saves, settings, display
preferences and Steam processes were unchanged.

### External measurement on the same surface

`solo-surfaceetw-02` repeated the common generation, uncapped settings and
native movement controls with fresh processes in CUO / loader / loader / CUO
order. All four used fixture SHA-256
`ABD04222B03C3801AC347FEBF8F9DC28E08D7C32348966F40DE1168DBEFB8A67`;
its callback and local frame stopwatches and replacement patches were off.
CUO used the original build above, not the adapter candidate below. Each
15-second idle and moving window was independently recomputed from DXGI
Present events paired before selecting starts inside the window. All eight
used interval 0 on one swap chain and had zero lost buffers or events, no
unmatched endpoints and no intervals ≥33.3 ms or ≥50 ms.

| Order | Idle submissions | Idle mean / p95 / p99 (ms) | Moving submissions | Moving mean / p95 / p99 (ms) |
| --- | ---: | ---: | ---: | ---: |
| BepInEx + fixture + CUO | 2069 | 7.2529 / 8.7258 / 10.3703 | 2005 | 7.4803 / 9.1975 / 11.0152 |
| BepInEx + fixture | 2296 | 6.5358 / 7.9520 / 8.9363 | 2283 | 6.5693 / 7.8750 / 8.6697 |
| BepInEx + fixture | 2250 | 6.6674 / 8.1009 / 9.0513 | 2211 | 6.7839 / 8.2254 / 9.6563 |
| BepInEx + fixture + CUO | 2031 | 7.3861 / 9.2607 / 10.8583 | 1968 | 7.6221 / 9.4736 / 11.3418 |

The full terrain matched the earlier surface sweep. All four started at
x=0, y=502.615–502.616 and ended at `(34.085, 471.616)`; local terrain
matched within each endpoint, and the route readback showed 166.35–168.06
units of travel. All four started with 49 animals, 6 nearby items and no
nearby animals; CUO had 364 native items and 5766 objects versus 369 and
5760 with the loader and fixture alone. This repeats the direction seen in
Unity timing without a frame-loop sampler: adjacent differences were
**+0.72 ms idle** and **+0.84 to +0.91 ms moving**. It does not isolate
which code, rendering or scheduling work accounts for the difference and
is still not a stock three-way gameplay comparison. All clients exited;
checked native settings, saves, display and Steam were unchanged.

### Callback cost and repeatability on the surface

`solo-surfacescopes-01` used CUO in all four fresh processes, with callback
stopwatches off / on / on / off (fixture SHA-256
`596EBB57FFFD453860C42FD9F38BA6BAE41642B65D06CB2EA0B5E130AA48E881`).
The terrain, idle position, 364 native items and 49 animals matched; routes
and nearby activity could vary. The collector did not skip game or CUO
methods. Full windows were independently recalculated.

| Unity frame time (mean / p95 / p99, ms) | Off 1 | On 1 | On 2 | Off 2 |
| --- | ---: | ---: | ---: | ---: |
| Idle | 8.022 / 10.161 / 11.964 | 6.866 / 8.399 / 10.322 | 6.749 / 8.353 / 10.431 | 5.978 / 7.800 / 9.148 |
| Move | 7.578 / 9.711 / 11.050 | 6.898 / 8.620 / 10.109 | 6.836 / 8.417 / 10.090 | 6.707 / 8.237 / 9.977 |

No interval reached 33.3 ms. Across the four timing-on windows, the sum of
`PluginHost.Update`, `LateUpdate` and `OnGUI` was 0.465–0.471 ms per frame,
including 0.327–0.335 ms for the adapter pump and 0.075–0.081 ms for UI Update
(both nested inside `PluginHost.Update`). The callback scopes include waits
inside the callbacks; they do not time all CUO hooks called by native game
methods or separate native simulation, render submission and GPU work. The
first timing-off process averaged 2.04 ms more than the last while idle and
0.87 ms more while moving. This spread makes the earlier loader/CUO delta
unsuitable as a precise cost estimate; subtracting the callback sum would not
identify the remaining cost. The scopes narrow where to look next but do not
identify a removable bottleneck. All four clients exited with the same
isolation checks as the sweep.

### Generation-state read in ordinary frames

The adapter's `HarmonyTraverse.IsGenerating()` ran about 36 times per frame
in `solo-surfacedomains-01`. It queried the live `generatingWorld` and
`instantiatingWorld` flags through two `Traverse` reads when both flags were
false, the ordinary gameplay case. The flags still need to be read on every
call: a half-built world must not be treated as ready. The change reads the
public flag directly and binds a typed field ref once for the private flag;
it caches the accessor, not the world or the flag value.

Two A/B/B/A runs used the same ground and route controls above, with eight
18-second windows per run and the same timing hooks in all rows. The fixture
SHA-256 was `ABD04222B03C3801AC347FEBF8F9DC28E08D7C32348966F40DE1168DBEFB8A67`.
`solo-surfaceaccessor-01` replaced only the read in-process to test the cause.
`solo-surfacecandidate-01` instead overlaid the compiled adapter, with no
replacement patch, on the unchanged CUO baseline. Baseline and candidate
adapter SHA-256, respectively:

- `3522E10BB2FD79FCB36EE7E763C0D3B7AB8782F14B7114BE7D1F1EDCD82F9949`
- `4F93DECB672AD7E465FED9D6F7F77E80E05DB33EE5C1EE1E99083F228E18D2A5`

| Comparison | Old read (ms/frame) | New read (ms/frame) | Old largest call in each window (ms) | New largest call in each window (ms) |
| --- | ---: | ---: | ---: | ---: |
| In-process replacement | 0.0714–0.0759 | 0.0121–0.0131 | 3.48–3.76 | 0.09–0.12 |
| Compiled adapter | 0.0756–0.0938 | 0.0134–0.0145 | 3.50–3.63 | 0.06–0.14 |

The compiled comparison preserves the call count and removes roughly
0.06–0.08 ms per frame from this measured scope. No window recorded a frame
interval ≥33.3 ms. The same-implementation controls still varied in whole-frame
time, so these data do not establish an FPS gain of a particular size or the
cause of an actual gameplay stall. GC collection counts were lower in both
candidate comparisons, but the counters are process-wide and do not identify
why any given call took longer.

`pair-pilot-06` used the same compiled adapter on both isolated IP-direct
clients, with read-only probe SHA-256
`2E3B428408F4BC22800F6FC99A1C08A65F44859273EAC0EBF1DAA82C6069DF4D`.
The candidate agreed with independent reads of the two live flags through
menu (3525 host / 3890 guest observations), generation alone (21 / 21), both
flags set (17 / 17), and settled world (1722 / 2351). Instantiation alone was
not observed. Both clients reached the same live run, cleared the start gate
and stayed in that run through the sample. Both logs recorded Steam startup
errors in the offline boxes; the guest also reported enemy match-hint
warnings. Neither log reported an in-world error. This is a start/generation
regression check, not a descent, restore, or Steam transport check. Both
clients exited and checked native files, display and Steam were unchanged.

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

A stock normal-run comparison needs external capture and a verified way to
enter comparable gameplay without a fixture. The surface generator draws
its terrain seeds from the live random stream; selecting the same preset
alone does not match the map. Loading the same native save is not a common
entry either: the [CUO save patch](../../src/CasualtiesUnknownOnline.GameAdapter/Patches/SaveSystemTryLoadGamePatch.cs)
returns `false` after `bridge.OnNativeSaveSlot()`, so CUO reads its own world
archive rather than `save.sv`. With manual entry, repeated fresh maps can
compare a common start-of-run workload class, but not the same terrain. Keep
such a comparison separate from the matched-terrain fixture above.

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
