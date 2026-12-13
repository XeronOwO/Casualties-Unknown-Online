# Layer generation and arrival

- Priority: High
- Status: Review

## Design

[docs/design/game/worldgen-and-layers.md](../../design/game/worldgen-and-layers.md) uses the host's route at generation for
chip placement and the native modifier draw. A mid-layer Continue applies the live route after generation.
Each side uses the height at native placement when distributing traps. The
[floor panel](../../design/mechanics/layer-advance.md) belongs to the host and movement belongs to each body.

## Two-client verification

The 2026-12-14 boxed run `team-route-20261214-c` used an offline host and two Sandboxie clients. The application build `0.1.0+5fde2765b` passed the scanner winner, same-layer Continue, both depth-1 chip identity/position reads, and the ending branch. The third client passed both private-message directions, Chinese rendering and empty-Enter close. The chip pickup and scanner-clear regression is added to `mercenary-route`; its result belongs to the next run. Desktop Steam stayed untouched.

| Class | Setup | Expected result |
| --- | --- | --- |
| Machine and visual | `run-settings`, `layer-panel` | Verify both movement settings, both arrival orders, leaving and returning, and host-only choices at 50% and 100%. |
| Machine | `pod-team-wait` from depth 0 or 1 | Both sides report matching cactus positions and no solid overlap with their native standing box. The first attempt failed before trigger with the host crouched under low headroom; the staging anchor now reserves standing space under the drill pod and at the host wait point. A repeat is pending. |
| Machine | `ending` with no scarf, then a guest carrying the only scarf | Both play the breach and follow into the lab in the first run. In the second, only the guest has the scarf and reaches the exit first. Both play Merc once and the archive records Merc. |
| Machine and visual | Simultaneous guest and host scanner use, then same-layer Continue | Only the winner gets XP and the crafting screen. Both see the scarf recipe. Descent promotes the route. Rejoining and restoring preserve layout and learned costs. Depth-1 found the same generated item id at `(-149.083984,-24.9382324)` on both sides; both native markers targeted its locked scene copy. The shared-pickup regression is pending. |
| Machine and visual | Guest finishes first, then joins late. Repeat on a miss and with no ground items | Both sides see the native title, light, terrain and liquids once. The native draw uses the same RNG continuation. |
