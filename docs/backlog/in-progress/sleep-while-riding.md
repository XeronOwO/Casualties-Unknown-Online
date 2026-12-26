# Resting on a teammate

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Issue 4 and 5

## Design

[Carry](../../design/mechanics/carry.md) in `docs/design/mechanics/carry.md`.

## Expected outcome

By default a rider cannot start a nap on a teammate. A host may enable this as a multiplayer rule. A voluntary nap must retain its source and ordinary wake rules. Distinguish actual forced effects from a voluntary action and check the reverse order of mounting and sleeping.

## Observations on `97b841330`

The host reported four frames with the rider displaced from its pinned position and two with limbs trailing the root. This supports a presentation issue on the carrier as well as the reported rider problem. It does not establish why the rider retained ragdoll physics.

## Run sheet

- [ ] Exercise both settings and both roles. Verify the reason shown for voluntary sleep and genuine effects.
- [ ] During allowed sleep the carrier can walk and jump without tumbling the rider. Wake while mounted and dismount without a lingering ragdoll or an unintended fall. Check interruptions and normal injuries.
