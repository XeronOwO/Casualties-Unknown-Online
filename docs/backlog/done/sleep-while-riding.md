# Resting on a teammate

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Issue 4 and 5

## Design

[Carry](../../design/mechanics/carry.md) in `docs/design/mechanics/carry.md`.

## Expected outcome

By default a rider cannot start a nap on a teammate. A host may enable this as a multiplayer rule. A voluntary nap must retain its source and ordinary wake rules. Distinguish actual forced effects from a voluntary action and check the reverse order of mounting and sleeping.

## Observations on `97b841330`

The host reported four frames with the rider displaced from its pinned position and two with limbs trailing the root. This supports a presentation issue on the carrier as well as the reported rider problem. It does not establish why the rider retained ragdoll physics.

## Interaction

A rider uses the same rest controls as on foot. With the new setting off, no
voluntary entry can spend an item or start the nap on a teammate. With it on,
the rider sees ordinary sleep and can wake early only where that separate
setting permits it. The carrier keeps walking and jumping. A recovered rider
can get off and move normally. Changing the rule affects the next attempt.

Medication and exhaustion still take effect. A teammate can rescue an
unconscious sleeper without waking them or curing injuries. Check the carrier
and rider views, both network roles, and the transition back to moving alone.

## Cause and implementation

The local nap marker skipped riders, so ordinary naps looked forced. The
native eligibility check now covers the wound panel, bag and trader. The
owner tracks the two nap variants and the trader's direct rest action.
Medication retains its own wake restriction.

Forcing the standing flag on every conscious frame could restart collapse
before shock decayed and bypass the game's restoration of mass and collision.
The rider now uses the native stand check. Visuals follow the carrier during
jumps without feeding false ground contact into gameplay. Recovered riders
step down only where the space below is clear and the floor is within reach.

## Run sheet

- [x] Exercise both settings and both roles. Verify the reason shown for voluntary sleep and genuine effects.
- [x] During allowed sleep the carrier can walk and jump without tumbling the rider. Wake while mounted and dismount without a lingering ragdoll or an unintended fall. Check interruptions and normal injuries.

## Verification, 2026-12-26 to 2026-12-27

**Passed.** Run `direct-body-carry` and `rider-sleep` together with paired body
details enabled on a fresh two-client IP world. Native game `27388784` and
Acceptance `0.1.0+fc99825862a5c6d996eb51a1de72d396a37f3fab-dirty` were
verified against 58 installed files. Both processes verified 372 patch
targets. The final Game Adapter SHA-256 was
`1D21262C4D7ECD804FF77FB1F7659232035476DA6C3DAC55C49DCAA000966BAE`.

The initial rule test failed on an unknown rule. An intermediate build passed
the physics checks but showed a 128 degree torso tilt when standing. Measuring
the full transition exposed a second tilt of 106.5 degrees on release. The
final check samples both views through walking, jumping and waking, then
checks the body on release. The input driver releases each direction after a
short step. Holding it across camera captures had taken a carrier off a ledge,
which correctly triggered automatic release instead of a normal landing.

Both players were eligible on foot at 20 energy. On a teammate the disabled
rule rejected the native wound panel action. Enabling the rule allowed that
same action and showed the ordinary wake button. Turning the rule off again
left sleep intact. Each rider woke from the HUD, regained standing and a
working collider at mass 49.28, then stepped onto the floor and walked away.
The root resumed simulation and no limb entered independent physics on release.

| Rider | Host frames | Member frames | Peak tilt asleep | Peak tilt during wake | Tilt at release |
|---|---:|---:|---:|---:|---:|
| Member | 176 | 274 | 51.8 degrees | 61.2 degrees | 66.4 degrees |
| Host | 357 | 131 | 60.2 degrees | 69.4 degrees | 9.5 degrees |

The paired jump, recovery and dismount views showed the rider supported and
then moving independently. With the rule off, a mounted member used mushtail,
retained a medication amount of 150 and could not wake early. The host picked
up the sleeping member again without waking them. The carry control covered
falls, death, disconnection and flight. The native stand check still requires
working legs, consciousness and shock below 10. The bag wear and trader paths
were inspected in source. The live voluntary action used the wound panel.

The sleep case took 56.6 seconds with no warnings or errors. The carry control
took 82.7 seconds with two host disconnect warnings and one member content
warning. The suite counted three more warnings and no errors outside cases.
The isolated guest also logged a Steam initialization error at startup,
before the IP suite began. This run made no Steam transport claim.
The solution built cleanly. All 8,266 functional tests and 948 repository
checks passed after updating the patch catalog and the coverage counts.
Formatting of the changed C# files passed with a workspace loading warning.
