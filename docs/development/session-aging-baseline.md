# Frame timing in isolated IP-direct and Steam sessions

Use these runs to distinguish a slower session at a comparable view from a
heavier workload. For frame costs by subsystem, see the
[runtime frame baseline](runtime-frame-baseline.md). For offline controls,
see the [standalone frame baseline](standalone-frame-baseline.md).

Both runs used game `26666273` (native managed assembly SHA-256
`48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1`)
and Debug `0.1.0+7c42dcabc3b09efab7a9735a29e0bc2d47989e5c`. Two isolated
clients stayed in one surface-layer session per run, at 1280 × 720 windowed,
VSync 1, no explicit cap, muted and at 1× game speed. Acceptance-only probes
measured real elapsed time between consecutive `LateUpdate` calls, not
GPU time, displays or a particular method. A shared start aligned the
12-second windows; the first two seconds were discarded. Memory readings
are external process counters except where marked managed.

## Moving samples with added items

`pair-soak-01` used probe SHA-256
`E397A32F81FE9684388F135D7E563447969550507AD079BEB33360EB44E6F6EE`.
Before each sample both clients stood within 0.4 world units of the same
initial position. They ran the same left/right input pattern. Between
samples they alternated movement and the host spawned seven bandages per
interval through the native item factory. From the first census, samples
began after roughly 0, 320 and 639 s.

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
The host's private bytes ended 26.7 MiB higher, the guest's 2.4 MiB lower.
The same input produced different travel distances, so this does not hold
simulation load constant. There were two Steam startup errors per side, no
in-world errors, and 9 host / 101 guest warnings across the log. Both clients
exited after 715.0 s; the probe was removed and checked native files, display
preferences and Steam processes were unchanged.

## Stationary samples after two active intervals

`pair-soak-05` used probe SHA-256
`9C16CF5FF23AC4AEC6D9EB8E8A5D6D70724ADF4AA562A95A079D8DF35BC4657E`.
The clients alternated left/right input for two 15-minute intervals, with
no deliberate item spawns. Before each sample they returned to their
starting surface position within 0.01 units, then stood still without
movement input. Local and remote travel were at most 0.01 units during the
covered frames. Each retained sample was 9.98–9.99 s. Times below are from
the first census, not from client startup.

| Role / window | Elapsed (s) | Frames | Mean / p95 / p99 (ms) | Frames ≥33.3 / ≥50 ms | Private / working set / managed (MiB) | Active objects |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Host early | 0.0 | 553 | 18.050 / 22.841 / 25.856 | 1 / 0 | 1641.0 / 1393.2 / 180.7 | 8362 |
| Host middle | 920.1 | 622 | 16.053 / 18.929 / 23.516 | 0 / 0 | 1629.4 / 1322.8 / 152.2 | 8546 |
| Host late | 1839.0 | 687 | 14.534 / 17.839 / 22.394 | 0 / 0 | 1651.8 / 1330.0 / 152.3 | 8390 |
| Guest early | 0.0 | 710 | 14.074 / 17.666 / 20.169 | 0 / 0 | 1591.6 / 1353.7 / 143.8 | 8481 |
| Guest middle | 920.1 | 778 | 12.841 / 15.332 / 16.756 | 1 / 0 | 1584.7 / 1294.9 / 137.1 | 8496 |
| Guest late | 1839.0 | 812 | 12.298 / 14.558 / 15.905 | 0 / 0 | 1585.7 / 1294.2 / 136.4 | 8380 |

Each census on both clients recorded 251 native items, 248 tracked world
items, 350 native animals, 350 enemy table entries, and zero runtime entities
or pending entity reports. Both means and p99 fell across the three windows.
The host's private bytes ended 10.8 MiB higher and the guest's 5.9 MiB lower;
working sets fell. These counters do not measure object retention. The view
and input were matched, but object activity and rendering load could still
change. This run had a different seed from `pair-soak-01`; comparing means
between the runs cannot isolate age or the cost of standing still.

Final state readback confirmed both clients remained in the same run. Each
CUO log had two Steam startup errors, three warnings and no in-world errors.
The launcher failed after readback: the sample label reused the variable
holding the launch tag, so automatic cleanup missed both clients and could
not retire the loaded probe. Separate cleanup verified each client's path,
process identity and original launch tag, closed both, retired the probe and
confirmed the checked display preferences matched. The failed cleanup did
not save the original file hashes and Steam process inventory, so this run
does not supply a before/after check for those two properties.

Neither run reproduced progressive slowdown in the sampled surface windows.
The stationary run better controls the player view, input and table size;
it does not cover hours of play, combat, layer changes or Steam transport.
Neither run attributes enough cost to a removable operation to justify a
product change. If degradation is reported, match the failing workload and
compare frame intervals, simulation/table census and targeted scopes at the
same view early and late in that session.

## Short Steam control across a guest restart

`steam-pilot-borderless-world-02` used retail `26666273` and Release
`0.1.0+497723e8d8ccc5b57ff87381b172207b1e967e65` (41 product DLLs, ZIP SHA-256
`1B1ECC9E29C081211BB6DC5181AA6D519DC8F1DD01B926EA20E906022A39A552`). Both
clients used disposable Unity profiles and the native achievement write guard
(guarded assembly SHA-256 `74C12C982D1901CA77715BF1AB60431D037848FAE874A5E82B24B32CDFAC8DC0`).
Both authenticated to Steam; the guest joined a world already running on the
host by lobby ID. Both then moved with their native direction binding. The host
observed the owned guest's abrupt exit as a lobby departure at 9.13 s. At 50.31 s
from the stop, a new guest process with the same identity had rejoined the same
lobby, run and layer with exactly one copy of its marked item. The host process
and body stayed the same. The original profile and Steam process stamps matched
at cleanup; both test game processes and listeners closed. This was not a Steam
friend invitation or a host-loss test.

Two paired 12-second idle windows, started 110.55 s apart, used 2560 × 1600,
VSync 1, no explicit cap and 1× game speed. The OS frame and game client rectangle
matched the physical monitor without decorations or foreground activation before
and after each interval. Unity reported `Windowed`; the borderless geometry was
verified at the OS level. The probe (DLL SHA-256
`B89E91174326E4A222B2233A7522F8F2505F9E107247E5FBFE729A70D1500BBA`)
uses per-process receipts: host samples 1 and 2, separate guest processes each
sample 1. Unity reported focus throughout; that flag is not OS foreground.

| Role / window | Intervals | Updates/s | p95 / p99 (ms) | Max (ms) | Intervals ≥33.3 / ≥50 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| Host before restart | 912 | 76.081 | 16.623 / 20.783 | 94.438 | 1 / 1 |
| Guest before restart | 745 | 62.180 | 20.489 / 26.980 | 118.748 | 2 / 1 |
| Host after restart | 927 | 77.435 | 16.664 / 20.549 | 32.466 | 0 / 0 |
| Guest after restart | 813 | 67.920 | 18.278 / 23.294 | 98.413 | 3 / 1 |

These are Unity update intervals, not presented or displayed FPS. The
conditions do not hold scene load and guest process age constant; the numbers
do not establish session aging, an optimization, or the cause of the spikes.
Earlier decorated-window Steam readings are not treated as this control.

## Steam control after forced host exit

`steam-pilot-host-loss-01` used the same retail build and Release ZIP as the
borderless control. Both clients had loaded the same run and moved through
native input over Steam. The host's manual `/save` committed layer 0, revision
838, with 267 item rows, two player rows and two character rows. The fixture
then stopped only the owned host game process; exit was observed in 0.18 s.
Both Steam processes and the guest game were left running.

| Observation from the deliberate stop | Reading |
| --- | --- |
| Guest's last observed active world state | 7.14 s; frame 14,597, body present |
| Guest's logged trigger | Host absent from the lobby at three consecutive checks, at +7.59 s; no host-silence watchdog line |
| First observed guest menu scene | 8.95 s; role None, lobby cleared, no native body |
| First read with the menu and both world flags false | 10.61 s; frame 14,840, same guest process |
| Logs from the pre-stop byte marks through cleanup | Host 0 warnings / 0 errors; guest 81 warnings / 0 errors (one host-absence warning and 80 enemy match-hint warnings during teardown) |

The host listener stayed closed and the original profile and Steam process
stamps matched at cleanup. This did not reproduce the intermittent return
with a live host, restart the host, load the archive or measure long-session
stability.

The guest queued a menu return without save authority before the session
cleared its role. In the same outgoing scene, 7 ms after the role was cleared,
its log recorded `[LayerReset]` and `Captured world baseline (1024x1024)`.
Six milliseconds later it established a host enemy baseline over 80 animals,
then logged 80 missing match hints. The native menu load did not start until
24 ms after the role cleared. This is a separate teardown fault: the outgoing
guest scene ran work reserved for a host or solo player. The logs do not
attribute the original host loss or an earlier intermittent return to that work.

Release `0.1.0+0db3f5ee2edf1d8ce9cdd29a8f115c6fe770fae6` handles a guest's
no-cut return before world work and fences the outgoing scene until Unity
replaces it. Host and solo cuts remain at frame end. The registered IP
`host-crash-restart` case now requires both guest world flags to clear and the
count of authoritative guest baselines to stay unchanged before restart.
On that revision, 6,947 Release behavior tests and 843 repository gates
passed. The 41-DLL trial ZIP has SHA-256
`E05A7FD0A0450EF6A8F7189A0499DF2C9A3528F7D1621E644252524AB8F2D7C0`.
The elevated-worker attempt stopped before launch. The standard-user replay
`steam-pilot-guest-exit-0db3f5ee2-03` launched both isolated retail clients
with the exact ZIP DLLs and distinct online Steam identities. The guest
joined the host's running world by lobby ID, not by invitation.

| Scenario | Observation |
| --- | --- |
| Manual save, menu exit, Continue | Both frame-end cuts committed revision 681 on layer 0; Continue loaded that live archive (366 item rows, two player rows, two characters). The menu cut waited eight frames for one outstanding character report and proceeded with the earlier report. Both clients returned to layer 0 with new native bodies, and each retained its four recorded starter item identities exactly once. The guest followed without a manual rejoin. |
| Forced exit of the owned host after Continue | A fresh manual cut committed revision 1186. After the host process stopped, the same guest process reached `PreGen` with both world flags false, no body, no lobby and no session role in 9.69 s. Its log requested a menu return without save authority. |
| Host-loss log window, through cleanup | Host: 0 warnings and 0 errors. Guest: one host-absence warning and 0 errors; no layer reset, world or enemy baseline, match-hint warning, or save commit. |

Both acceptance clients and their listeners were gone at cleanup; the
original profile and Steam process stamps matched. This verifies the forced
exit and ordinary Continue paths on this ZIP. It does not cover a host
restart after the forced exit, Steam invites, or long-session stability.
