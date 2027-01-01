# World combat

- Status: In progress
- Priority: High
- Playtest 2027-01-01 · Cases 28, 38, 44

## Design

A nearby player sees and hears each explosion once and takes the hit
their own body would take there. Distant players still receive the shared
terrain changes. A spinning blade remains visible in flight, including
when it crosses the edge of a player's view. When a member cuts a damaged
pod, everyone sees its health fall together and the same debris after it
breaks. Returning to the area must not restore it. Check the same tools
against other destructible objects, including consecutive hits while a
target is being created or removed.

See [`docs/design/mechanics/world-interaction.md`](../../design/mechanics/world-interaction.md).

## Run sheet

- [x] **28** — A host explosion command can remove terrain without guest sound or visuals. Test near and far listeners and verify damage at controlled distances. The reported absence of damage is unconfirmed.

- [ ] **38** — A flying rotating blade can damage blocks and make sound while invisible to a guest. Preserve flight and track spawn, visibility, movement and destruction on both clients.

- [ ] **44** — Attack a damaged pod with a plasma cutter as a guest. Reconcile sustained damage, displayed health and breakage with host state and check comparable damageable objects.

### Log findings

- [ ] Investigate three unaddressed building hits whose fallback lookup
  missed. The guest missed two at one location before receiving a bulb
  from the destroyed fixture. The host missed a separate hit. Compare
  intact, destroyed and not-yet-materialized targets for both roles.
  Distinguish lost damage from a late replay after removal. Do not infer
  that any of these targets was the damaged pod from case 44.

## Findings and verification

- **28, command blasts.** The native action ran only on the host. Its
  terrain reports reached members without the explosion. After a successful
  command the host now sends its resolved point and damage options to each
  in-world member, including the issuer. The receiver checks the sender and
  layer, presents the blast and tests only its own body. It cannot reroll
  structural or item damage. Three new assertions failed before the fix.
  The focused command, building and hazard run passed 312 tests.
- Two isolated Direct IP clients ran retail 27388784 with Release acceptance
  artifacts based on 1c7b5baef. Both matched plugin 9D943C195C30, adapter
  1DEEE568AD50 and runtime 0369EE11C392 (SHA-256 prefixes). With radius 4,
  fixed muscle damage 1 and zero structural damage and recoil, an explosion
  34.6 units from both players created one audio source, one blast mark and
  visible particle objects on each client. Neither lost muscle health or
  hearing. Within a unit of the member and over 40 from the host, the same
  command reduced member muscle health by 11.97 and raised hearing loss by
  28.18. Host values held. Both clients created one explosion source and
  one new mark. This measures native audio playback requests, not loudness.
- **38.** The rotating hazard that breaks blocks is a fan. Releasing the
  same mount on both clients gave initial speeds of 2.50 and 4.82. The
  host copy then settled near (16, 488) in view while the guest copy was
  out of view near (28, 508). The blade-loss event alone cannot move it.
- **44.** The localized wreck is the spent high-powered drill pod. Both
  clients reported its creation at the same landing point with different
  keys. The host accepted both reports. Two separate targets at one
  position can show different health even when a hit is delivered.
