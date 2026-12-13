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

`team-route-20261214-d` used CUO `0.1.0+0ccff0c7ec9ca7748576253de22017b51f019589`: `pod-team-wait` passed with `crouching=false`, identical cactus fingerprints and zero body overlaps. The following `mercenary-route` row in that batch failed its depth-zero precondition because the previous row had advanced to depth 2; it was rerun alone in `team-route-20261214-e` and passed. In run `e`, the host picked up the exact shared chip through native pickup (`2044404432897`); both clients then read zero world copies, no tracked native chip and no scanner marker/position. Same-layer Continue, the single scanner winner, and recipe cost also passed on that build. Case-window warning/error counts were 296/0 host and 281/0 member in `e`; outside the case, each had 1/0. Screenshots were captured for both clients after pickup but not visually reviewed, so the marker appearance remains a visual check. Raw reports and captures are local under `.acceptance/team-route-20261214-{b,c,d,e}`.

| Class | Setup | Expected result |
| --- | --- | --- |
| Machine and visual | `run-settings`, `layer-panel` | Verify both movement settings, both arrival orders, leaving and returning, and host-only choices at 50% and 100%. |
| Machine | `pod-team-wait` from depth 0 or 1 | PASS in `team-route-20261214-d`: both sides had the same cactus fingerprint, `overlaps=0`, and the host was not crouched at the repaired pod. |
| Machine | `ending` with no scarf, then a guest carrying the only scarf | Both play the breach and follow into the lab in the first run. In the second, only the guest has the scarf and reaches the exit first. Both play Merc once and the archive records Merc. |
| Machine and visual | Simultaneous guest and host scanner use, same-layer Continue, then shared-chip pickup | Machine checks PASS in `team-route-20261214-e`: only the guest got scanner XP/UI, both retained the recipe and cost across Continue, and descent yielded chip `2044404432897` at `(-56.4398804,-190.163239)` on both sides. Host pickup cleared the chip, tracked target and marker on both clients. The captured after-pickup frames remain visually unreviewed. |
| Machine and visual | Guest finishes first, then joins late. Repeat on a miss and with no ground items | Both sides see the native title, light, terrain and liquids once. The native draw uses the same RNG continuation. |
