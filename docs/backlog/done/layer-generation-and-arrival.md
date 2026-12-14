# Layer generation and arrival

- Priority: High
- Status: Done

## Design

[docs/design/game/worldgen-and-layers.md](../../design/game/worldgen-and-layers.md) uses the host's route at generation for
chip placement and the native modifier draw. A mid-layer Continue applies the live route after generation.
Each side uses the height at native placement when distributing traps. The
[floor panel](../../design/mechanics/layer-advance.md) belongs to the host and movement belongs to each body.

## Two-client verification

On game `27388784`, `coop-parity-20261215-al` ran CUO `0.1.0+7c2d1617d172f75e00a1d3bbfbed8a7cd06d7d92`.
The two boxed IP clients took 27.7 s to set up. Times below include case setup. The log columns count warnings/errors.

| Case | Total / setup | Host | Guest | Reading |
| --- | --- | --- | --- | --- |
| `mercenary-route` | 81.9 / 18.2 s | 266/0 | 260/0 | Guest activation took XP from 420 to 670. The host stayed at 420. Continue preserved both values and both read cost 18. |
| `ending` | 81.9 / 18.2 s | 26/0 | 12/0 | The host won the simultaneous activation. Only the guest wore the scarf. Both clients reached the Merc screen. |
| `layer-arrival` | 111.5 / 34.8 s | 273/0 | 519/0 | Depth 1 rejoin agreed on 364 ground ids (`3830D9775126634F`), with no missing, duplicate or unknown item. |
| `machine-continue` | 173.8 / 118.2 s | 5/0 | 9/0 | Both restored 352 ground ids (`D4DEF00DE31D5941`) and battery `837527496334` in socket 1, at 0.8390 and 0.8388 charge. |

Both scanners pointed at the same locked chip `20237885898753`. The guest still saw the marker after the
host dropped its scanner. The host picked up the chip at 06:59:36.341. By 06:59:36.490 both clients reported
zero loose chips and no indicator, icon, marker or tracked target. The machine case rebuilt its session after
the interrupted menu entry in [the regression run](1.0-regression-sweep.md#december-15-repeat-and-recovery).

Boxed runs on 2026-12-14 used offline clients and left desktop Steam untouched. `team-route-20261214-b` (game `26666273`, CUO `0.1.0+5e3adb3c14e0021ad6cba43f650d275cd23c8874`) passed `mercenary-route` and `ending`. `team-route-20261214-c` (CUO `0.1.0+5fde2765bc5e1ac655928feae652e7ed55542ff1`) passed `mercenary-route` and third-client private chat in both directions, Chinese rendering and empty-Enter close. The scanner cases found one identical locked chip on both clients and both native markers pointed to it.

On CUO `0.1.0+0ccff0c7ec9ca7748576253de22017b51f019589`, `team-route-20261214-d` passed `pod-team-wait`. The scanner case starts its own world and passed after that case in `team-route-20261214-f`. The reviewed `host-after-pickup` and `guest-after-pickup` frames from `team-route-20261214-e` show the host holding the chip and the guest holding the scanner. Neither shows a marker at the right edge. A CUO window covers the centre, so these frames only establish the visible edge.

The following boxed runs used the same game build. Log pairs below count warnings/errors.

- `coop-parity-20261214-a`, CUO `0.1.0+7fc2230700440ae567bb4b62e41465e371b171a2`, paid 45.5 s shared setup. `layer-panel` took 26.2 s including 3.7 s setup, host 269/0 and guest 259/0. `run-settings` took 31.5 s with no extra setup, host 9/0 and guest 1/0.
- `coop-parity-20261214-b`, CUO `0.1.0+f6ae5388d6a2dcdfb132ea0a57f9d8a0fb354a1e`, paid 40.8 s shared setup. `mercenary-route` passed in 107.6 s including 28.2 s setup, host 332/0 and guest 288/0. `ending` stopped before crafting in 61.2 s, host 13/0 and guest 47/0. All eight ingredient IDs reached the guest on the surface but the native pickup check measured 10.5 to 11.4 units for some of them. The case now attempts the craft beside the scanner on the starting floor.
- `coop-parity-20261214-c`, CUO `0.1.0+db8e19f5fbc239e70789735935b97b43bda8fda9`, used 39.9 s shared setup. `ending` passed in 81.5 s including 18.1 s setup, host 38/0 and guest 113/0. The separate `sample-mod` check found the guest loading an older example assembly from the sandbox.
- `coop-parity-20261214-k`, CUO `0.1.0+0beaead27b3b9a02d8413ebb9fa379f6f186ec2d`, used 45.9 s shared setup. `ending` passed in 96.4 s including 22.8 s setup, host 32/0 and guest 21/0. After a guest reconnect and a new run, the in-game restart gave exactly four supplies in slots 1, 3, 4 and 5. Both clients reached the Merc screen with only the guest wearing the scarf.
- `coop-parity-20261214-l`, CUO `0.1.0+597fbaaa73ba77189304eefe8eb66e3702f56f8d`, used 46.4 s shared setup. `run-settings` passed in 39.2 s with no extra setup, host 7/0 and guest 3/0. On Desolate both clients read `startingsupplies=0` and the guest carried zero items.
- `coop-parity-20261215-d`, game `26666273`, CUO `0.1.0+714b97932f1ba67d206c2de1038bcbb35645e0a2`, used 3.3 s shared setup. `mercenary-route` passed in 91.4 s including 19.9 s setup, host 302/0 and guest 283/0. `ending` passed in 92.2 s including 20.4 s setup, host 34/0 and guest 20/0. Both players tracked chip `1902670512129` after Continue. The native image was enabled only for the guest, then both while each carried a scanner, only the guest when the host dropped theirs, and neither after pickup. The multiplayer HUD resolves direct local slots when drawing the depth line because each native scanner writes the same camera flag.

| Class | Setup | Expected result |
| --- | --- | --- |
| Machine and visual | `run-settings`, `layer-panel` | PASS in `coop-parity-20261214-a` for both movement settings and arrival orders, leaving, returning and host-only choices at 50% and 100%. Frames `host-046` and `guest-046` show two choices and none respectively. After descent the guest could jump with `forceWalk=false`. |
| Machine | `pod-team-wait` from depth 0 or 1 | PASS in `team-route-20261214-d`: both sides had the same cactus fingerprint, `overlaps=0`, and the host was not crouched at the repaired pod. |
| Machine | `ending` with no scarf, then a guest carrying the only scarf | PASS in `coop-parity-20261214-c`. Both played the breach and followed into the lab. In the next run only the guest had the scarf and reached the exit first. Both played Merc and the archive recorded Merc. |
| Machine | Guest crafts the scarf recipe at INT 16 using host-created shared materials | PASS in `coop-parity-20261214-c`. The native roll was 0.414878547 against a 50% failure chance. Both clients counted eight terminal IDs, no remaining ingredients and no scarf, including after the trip to the surface. The host chose Surface Breach. |
| Machine and visual | Guest scanner activation, same-layer Continue, shared-chip pickup | PASS in `coop-parity-20261214-b`. Only the guest got scanner XP and the recipe panel. Both retained the recipe and cost across Continue, then tracked chip `3491808411649` at `(-194.389191,297.075012)`. Host pickup cleared the chip, tracked target and marker on both clients. |
| Machine | Both players use a scanner before the host decision reaches the guest | PASS in `coop-parity-20261215-c` on game `26666273`, CUO `0.1.0+a57b50f8eadf1dc4174b5af44b81e6f1112fd26b`. Shared setup took 29.9 s. `ending` took 85.4 s including 18.2 s setup, host 31/0 and guest 21/0. Both unlocked the recipe at INT 18. The host alone opened and pinned it and gained 250 XP. The guest stayed at 420 XP. The guest's raw scanner flag went false while carrying a scanner, so check the actual image on a layer with a target. |
| Machine and visual | Guest finishes first, then joins late. Repeat on a miss and with no ground items | PASS in `coop-parity-20261215-x`. Both sides displayed the native title once and agreed on lighting, terrain, liquids and random state at entry and rejoin. |

## Arrival and recovery evidence

### Guest landing after a host removal

On game `27388784`, two boxed IP clients held the guest at the native modifier draw. The host destroyed
one published item. Both kernels recorded its terminal state before the guest resumed. A probe at the
return of `GeneratedItemReconcile.Apply` read the live object before the periodic snapshot could run.

`coop-parity-20261215-ai` on `0.1.0+c5e8dd8bcb09f36fe6a157c6a9916bc49ce27ab5` failed that check.
The guest landed 374 entries and removed the extra item `1657857376257` 57 ms later. The case took
37.8 s with 0 s setup, inside a 41.7 s run with 2.6 s shared setup. Host and guest logged 257/0 and
259/0 warnings/errors.

`coop-parity-20261215-aj` on `0.1.0+ced926a3916424438abaded48935c3c8a60f8ecc` passed all five cases
in 212.4 s with 27.0 s shared setup. Case totals include setup. The log columns count warnings/errors.

| Case | Total / setup | Host | Guest | Observation |
| --- | --- | --- | --- | --- |
| `layer-arrival` | 111.0 / 34.5 s | 270/0 | 525/0 | Item `3096671420417` stayed absent at first landing. Both clients had 330 ground ids (`4F1F71275815A64B`) on arrival and rejoin. |
| `world-fingerprint` | 3.1 / 0.6 s | 0/0 | 0/0 | Both clients read air at the mined cell and matched terrain. |
| `machine-continue` | 56.8 / 19.5 s | 10/0 | 12/0 | Continue preserved 343 ground ids (`2003657DDE860AC6`) and battery `71406006336` in the second socket on both clients. |
| `console-completion` | 5.7 / 0.6 s | 0/0 | 0/0 | Both Chinese clients completed the sort value and closed the selector. |
| `sample-mod` | 6.5 / 0.6 s | 0/0 | 0/0 | Both clients showed the current session role in the mod panel. |

The two `031` frames show the same native layer title. The description followed once after 6,013 and
6,086 ms. At depth 2 the host cleared 358 items. The guest generated 358 and then 363 on rejoin. Both
landed empty each time. Unity sprite tiling accounted for 256 host and 512 guest warnings. The guest
logged two early battery corrections on Continue, before the socket was visible. The two final socket
readings agree. The fixture exercises removal directly. Pickup, redrop and a new spawn while waiting
are covered by `ItemSnapshotSimulationTests`.

### Generation and modifier coverage

`coop-parity-20261215-x` used two boxed IP clients, game `27388784` and CUO `0.1.0+a96937b08fa9d214d5c29131c444a6f9b4c8ce20`. Shared setup took 2.4 s. Each duration includes the indicated case setup. Log counts are warnings/errors for host and guest.

| Case | Total / setup | Host | Guest | Observation |
| --- | --- | --- | --- | --- |
| `layer-arrival` | 113.0 / 32.6 s | 301/0 | 546/0 | The guest waited for the host twice. Both rejoined layers matched. |
| `run-settings` | 21.8 / 0 s | 6/0 | 1/0 | Both read `eldercount=4` and `allowlayerendmovement=False` on Desolate with Endless. |
| `pod-team-wait` | 26.6 / 0.6 s | 1/0 | 1/0 | Both found 131 cacti at depth 2, hash `0BC2D5E6A163E71D`, no spawn overlap. This measures layout only. |
| `machine-continue` | 46.3 / 14.3 s | 26/0 | 47/0 | The real Continue button set `loadedRun=true` with no native file selected. Both clients retained 182 ground items, hash `DAF04F97D56911A8`, and the occupied charger socket. |

At depth 1 both `host-032` and `guest-032` show the unobscured native title `Layer 2` and `Stable Deeper gravel lands`. The modifier description appeared once, 6030 and 6044 ms after release. Terrain `029C284EFD5F7620`, liquids `78BEB9435B46F3DE`, random state `95663641772354F39605DCFB1BB93D96` and 332 ground identities `C3AF3A00A90F8376` agreed on arrival and rejoin.

At depth 2 the draw missed. Both clients recorded zero stale descriptions, terrain `59592A179AE1414D`, liquids `4D3F225526188752` and random state `5572FCF0994D97F8F89BFC8211FA01CF`. The host removed 337 ground items. The guest generated 337 on arrival and 332 on rejoin. Both final ground lists were empty each time. Neither side ran fluid bands during generation.

Earlier probes on `26666273` reproduced two races. `coop-parity-20261215-m` registered 181 items then lost the list on a second baseline capture. In `-n` the 201 restored items acquired an extra drop at `(96,619)`. `-o` on `0.1.0+082e1b9484a42c1bdc3c3f704f34b7aaa1c4d0c9` restored 365/365 on both clients (`41CE8EC7DE2A4F55`). In `-r` identical placement diverged after 32 host simulation bands. `-s` traced separate container drains and `-u` traced a pump during generation. `-v` on `0.1.0+8478ee282bcd557f7d0271eb1bb02ec635f9b476` matched the flooded draw and 310 ground identities, but a pending description could survive a descent. The next run `-w` hit a new game build during startup. The measurements above cover the resulting fixes.
