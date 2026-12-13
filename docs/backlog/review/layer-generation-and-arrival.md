# Layer generation and arrival

- Priority: High
- Status: Review

## Design

[docs/design/game/worldgen-and-layers.md](../../design/game/worldgen-and-layers.md) uses the host's route at generation for
chip placement and the native modifier draw. A mid-layer Continue applies the live route after generation.
Each side uses the height at native placement when distributing traps. The
[floor panel](../../design/mechanics/layer-advance.md) belongs to the host and movement belongs to each body.

## Two-client verification

These checks await a live pair. The desktop Steam client was already running during preflight.

| Class | Setup | Expected result |
| --- | --- | --- |
| Machine and visual | `run-settings`, `layer-panel` | Verify both movement settings, both arrival orders, leaving and returning, and host-only choices at 50% and 100%. |
| Machine | `pod-team-wait` from depth 0 or 1 | Both sides report matching cactus positions and no solid overlap with their native standing box. |
| Machine | `ending` with no scarf, then a guest carrying the only scarf | Both play the breach and follow into the lab in the first run. In the second, only the guest has the scarf and reaches the exit first. Both play Merc once and the archive records Merc. |
| Machine and visual | Simultaneous guest and host scanner use, then same-layer Continue | Only the winner gets XP and the crafting screen. Both see the scarf recipe. Descent promotes the route. Rejoining and restoring preserve layout and learned costs. |
| Machine and visual | Guest finishes first, then joins late. Repeat on a miss and with no ground items | Both sides see the native title, light, terrain and liquids once. The native draw uses the same RNG continuation. |
