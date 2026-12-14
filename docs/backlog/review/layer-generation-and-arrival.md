# Layer generation and arrival

- Priority: High
- Status: Review

## Design

[docs/design/game/worldgen-and-layers.md](../../design/game/worldgen-and-layers.md) uses the host's route at generation for
chip placement and the native modifier draw. A mid-layer Continue applies the live route after generation.
Each side uses the height at native placement when distributing traps. The
[floor panel](../../design/mechanics/layer-advance.md) belongs to the host and movement belongs to each body.

## Two-client verification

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
| Machine and visual | Guest finishes first, then joins late. Repeat on a miss and with no ground items | Both sides see the native title, light, terrain and liquids once. The native draw uses the same RNG continuation. |
