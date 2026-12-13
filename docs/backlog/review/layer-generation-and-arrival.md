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

`team-route-20261214-d` used CUO `0.1.0+0ccff0c7ec9ca7748576253de22017b51f019589`: `pod-team-wait` passed with `crouching=false`, identical cactus fingerprints and zero body overlaps. Its following `mercenary-route` exposed that the case relied on whichever depth a prior row left behind. The case now explicitly starts a fresh run. The combined `team-route-20261214-f` then passed both rows in order, including the scanner, Continue and pickup checks; `mercenary-route` paid 37.0 s setup for its fresh run and passed in 76.6 s total. In `f`, both clients agreed on chip `5007931867137` at `(249.133636,143.416656)`; host pickup cleared the world copy, tracked target and scanner marker on both clients. Case-window warning/error counts were 307/0 host and 291/0 member; outside the cases, host had 1/0 and member 3/0. The earlier isolated `team-route-20261214-e` also passed pickup and marker clearing and has captured frames, but they were not visually reviewed, so the marker appearance remains a visual check. Raw reports and captures are local under `.acceptance/team-route-20261214-{b,c,d,e,f}`.

| Class | Setup | Expected result |
| --- | --- | --- |
| Machine and visual | `run-settings`, `layer-panel` | Verify both movement settings, both arrival orders, leaving and returning, and host-only choices at 50% and 100%. |
| Machine | `pod-team-wait` from depth 0 or 1 | PASS in `team-route-20261214-d`: both sides had the same cactus fingerprint, `overlaps=0`, and the host was not crouched at the repaired pod. |
| Machine | `ending` with no scarf, then a guest carrying the only scarf | Both play the breach and follow into the lab in the first run. In the second, only the guest has the scarf and reaches the exit first. Both play Merc once and the archive records Merc. |
| Machine | Guest crafts the scarf recipe at INT 16 using host-created shared materials | Acceptance case added; live run pending. Expected: the native 50% no-product roll consumes all eight materials on both clients, leaves no scarf, and the host commits Surface Breach. |
| Machine and visual | Simultaneous guest and host scanner use, same-layer Continue, then shared-chip pickup | Machine checks PASS in the combined `team-route-20261214-f`: only the guest got scanner XP/UI, both retained the recipe and cost across Continue, and descent yielded chip `5007931867137` at `(249.133636,143.416656)` on both sides. Host pickup cleared the chip, tracked target and marker on both clients. The captured after-pickup frames remain visually unreviewed. |
| Machine and visual | Guest finishes first, then joins late. Repeat on a miss and with no ground items | Both sides see the native title, light, terrain and liquids once. The native draw uses the same RNG continuation. |
