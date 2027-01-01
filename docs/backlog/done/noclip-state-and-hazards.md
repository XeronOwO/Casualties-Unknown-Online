# Noclip

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 36, 37, 40

## Design

In flight, releasing the movement keys should leave the player hovering,
even after a loss of consciousness. Mining inside rock should sound like
mining. A flying player should neither attract attacks nor take damage,
be grabbed, embed cargo or be pulled away from their flight position.
Other players remain ordinary targets. Turning flight off restores normal
gravity, targeting and contact at the current location without replaying
an accumulated fall. Test both the host and a joining client. Check effects
at their sources and at the player, including remote presentation.

See [`docs/design/mechanics/world-interaction.md`](../../design/mechanics/world-interaction.md).

## Run sheet

- [x] **36** — After repeated knockouts and recovery, releasing upward movement can cause a fall. Verify stable flight and correct release on exit.

- [x] **37** — Audit targeting, hits, entanglement and forced movement, including sonic gun damage, grab grass, falls and fractures, cargo embedding, ragdoll drops and snapback, and ceiling turrets. Cover native behaviour as well as multiplayer paths. Ensure normal hazards resume on exit.

- [x] **40** — Mine from inside a block without descending. Check for a stale falling wind loop after sustained mining. Toggling noclip again currently clears it. Verify both the sound and physical state without toggling.

## Outcome

The console now owns movement for the whole body. Ragdoll entry used to
restart limb physics while the root stayed suspended. Flight clears recoil
before the native wind calculation and suppresses contact without changing
the player's wounds. The player stream carries flight independently of
consciousness. Host target selection skips flying players, including when
the host is the last candidate. The owner's local checks exclude hazards
that test distance instead of colliders. Turning off flight while riding leaves
the carrier in control of the passenger.

## Evidence

Retail 27388784, two isolated Direct IP clients, Release acceptance build
based on bfd3c63a5. The checks used in-process input, real body physics and
controlled native hazard calls.

- **36.** Before the fix, releasing upward movement after a knockout left
  the host root at 496.96 while the torso fell to 443.03. On adapter
  A22E354131D2 both roles ascended, released the bound key and recovered
  twice without independent limb motion. On the final build both repeated
  two knockouts and a downward impulse. Root and torso held their heights,
  velocity stayed zero and neither set of rigidbodies resumed simulation.
  Leaving flight while unconscious restored limb simulation immediately.
- **37.** Both clients rejected the heart's insertion trigger, a charging
  and a forced-ready sonic cannon, and the grabbing plant. The turret
  resolver, crystal pursuit and laser drone had no eligible target with
  both players in flight. With the host flying they could still select a
  nearby ordinary member below the turret in clear sight. Landing restored
  normal targeting and contact. On the host a nearby native explosion kept
  consciousness at 100 with zero hearing loss in flight. At the same offset
  on foot it caused a knockout and 35.23 hearing loss. Cargo was checked at
  the native cutscene gate, without running a full extraction sequence.
- **40.** A stationary impulse previously left the member's falling wind at
  full volume. With adapter A22E354131D2 the member used a heavy drill 18
  times inside solid wood. The occupied cell cleared, nearby solid cells
  fell from 35 to 31, height held at 480.50 and wind and velocity stayed
  zero through 54 sampled frames. The final pair also cleared an injected
  downward velocity of 90 without toggling flight.

The final clients matched plugin 181C64E18CE5, adapter 40EF8425288D and
runtime 507B272CAEE9 (SHA-256 prefixes), with 395 verified patch targets
each. Repeat with the **world-commands** and **enemy-opening** scenarios.
Both passed, including ordinary enemy attacks, rejoin and continue.
The shared stream change passed 9,046 functional tests and 1,010 normative
checks. The final hearing change passed a Release build, 1,465 focused
tests and solution formatting. Wind was measured at its audio source.
