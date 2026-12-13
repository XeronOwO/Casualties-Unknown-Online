# Layer generation and arrival

- Priority: High
- Status: Review

## Design

[docs/design/game/worldgen-and-layers.md](../../design/game/worldgen-and-layers.md) uses the host's route at generation for
chip placement and the native modifier draw. A mid-layer Continue restores the host's live route after
generation. Each side uses the height at native placement when distributing traps. The
[floor panel](../../design/mechanics/layer-advance.md) belongs to the host and movement belongs to each body.

## Two-client verification

These checks await a live pair. The desktop Steam client was already running during preflight.

| Class | Setup | Expected result |
| --- | --- | --- |
| Machine and visual | `run-settings`, `layer-panel` | Verify both movement settings, both arrival orders, leaving and returning, and host-only choices at 50% and 100%. |
| Machine | `pod-team-wait` from depth 0 or 1 | Both sides report matching cactus positions and no solid overlap with their native standing box. |
| Machine and visual | Same-layer Continue after the host activates the scanner | Layout stays fixed. The host sees the saved scarf recipe with its saved cost. Descent and late join agree on the route and modifier. |
| Machine and visual | Compare early and late snapshots on a layer with a modifier | Each client gets the native title, light and fog once. Check generated items against host identities and confirm that a second snapshot does not add another copy. |

Guest activation of the scanner during the layer needs a separate ownership check. If independent
draws disagree after initialization, native `Disable` cannot restore terrain or liquids already changed.
