# Liquid movement

- Status: Done
- Priority: Medium
- Playtest 2027-01-01 · Case 24

## Design

Walking or falling into a pool should feel the same for either player as
it does in the base game. A change in liquid or immersion may affect speed
and buoyancy. Stepping out should end the effect without a jump back to
the previous position. A nearby observer should see the same movement.

Compare dry travel, partial immersion and a submerged body at a common
entry speed and input. Check what changes the player's actual velocity
and what only affects the observer. Keep native differences between
liquids unless the multiplayer implementation changes the result.

See [`docs/design/mechanics/world-interaction.md`](../../design/mechanics/world-interaction.md).

## Run sheet

- [x] Measure resistance in water and glowing algae under matched depth, speed and input. Water appeared to provide little resistance while algae slowed movement sharply.

- [x] Audit all liquids, including mod registrations, with native, host and guest bodies. Distinguish intended differences from omitted forces or correction artifacts before changing movement.

## Verdict

Keep native movement. The body samples the cell containing its center.
Submerging the feet alone leaves the torso dry. On each physics step,
water retains 91.5% of horizontal speed and glowing algae retain 80%.
Algae also lift the character more strongly. Scuba gear halves the
horizontal loss on the torso. A moving current can separately cause slip.
Only the owner runs body physics. An observer receives the resulting pose.

## Verification

On 2027-01-02 both isolated IP clients ran the Release build verified in
[Craft artwork](craft-artwork-scale.md#verification), now committed as
`8c9d22da2`. The native reference is the installed Assembly-CSharp
(SHA-256 prefix `5F6C7BB747CD`), specifically `FluidManager.WaterInfo`,
`LiquidAffect.FixedUpdate`, `Body.FixedUpdate` and `WaterPusher`.
The reference values below come from the native methods. The two live
columns measure CUO owners. No separate unmodified client was run.

Starting at (5, 0) without scuba gear, `body-fluid-forces` measured one
native fixed update on the torso. Each side also matched the reference
for all 15 limbs in water and algae. Lava was confined to the torso test
to avoid invoking limb damage. The installed example supplied the only
additional world fluid. Craft's bottled liquids do not register pools.

| Cell | Native or declared velocity | Host | Guest |
| --- | --- | --- | --- |
| Empty | 5, 0 | 5, 0 | 5, 0 |
| Groundwater | 4.575, 0.6 | 4.575, 0.6 | 4.575, 0.6 |
| Glowing algae | 4, 2 | 4, 2 | 4, 2 |
| Oil | 3.75, 0.5 | 3.75, 0.5 | 3.75, 0.5 |
| Sap | 4, 1 | 4, 1 | 4, 1 |
| Dirty water | 4.575, 0.6 | 4.575, 0.6 | 4.575, 0.6 |
| Lava | 3.5, 3 | 3.5, 3 | 3.5, 3 |
| Red sludge | 3.25, 1.5 | 3.25, 1.5 | 3.25, 1.5 |
| Example tonic | 4.575, 0.6 | 4.575, 0.6 | 4.575, 0.6 |

In a disposable world enclose a 32-cell flat lane with six rows of air
above an indestructible floor. Keep currents off. Use `fluid-lane` on the
host in fill mode with the first interior x coordinate and the floor y
coordinate. Set the depth to 0, 1 or 6. Track both clients, use `stage-bind`
with right and step, then stop both observations. Compare the eighth
physics sample with right input, checking foot, center and head cells.
An earlier wooden floor broke during the test. Exclude that run.

| Exposure | Host horizontal speed | Guest horizontal speed |
| --- | ---: | ---: |
| Dry | 12.842 | 12.913 |
| Feet in water | 12.867 | 12.988 |
| Feet in algae | 12.638 | 12.987 |
| Submerged in water | 9.715 | 9.716 |
| Submerged in algae | 6.753 | 6.750 |
| Drained | 12.986 | 12.990 |

After each step the observer and owner finished within 0.003 horizontal
units. This measures settled positions. It cannot exclude transient
network corrections in the original session. The separate
`direct-body-liquid` case with body detail enabled passed in 8.7 seconds
with zero warnings or errors on either side. Host-driven algae currents
drained both balance meters before the ragdoll check. The Release suite
build, 237 focused tests and suite format check passed.
