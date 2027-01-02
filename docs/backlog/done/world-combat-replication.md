# World combat

- Status: Done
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

- [x] **38** — A flying rotating blade can damage blocks and make sound while invisible to a guest. Preserve flight and track spawn, visibility, movement and destruction on both clients.

- [x] **44** — Attack a damaged pod with a plasma cutter as a guest. Reconcile sustained damage, displayed health and breakage with host state and check comparable damageable objects.

### Log findings

- [x] Investigate three unaddressed building hits whose fallback lookup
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
- **44, verified fix.** Only the native ascent creation site marks the
  wreck as a shared layer fixture. The ordinary rider's wreck and explicit
  creations keep their runtime identities. Two fresh clients at depth 10
  each had one wreck at the same position and angle. The member's plasma
  cutter landed nine hits and took both readings from 100,000 to 98,650.
  Rejoining retained one wreck at that health. Six further hits produced
  97,750 on both sides. With both copies staged at 225 for a short lethal
  test, two more hits removed both copies. The native wreck has no item
  drops. It stayed absent after the member left and returned again.
- **Unresolved hit reports.** All three previous misses map to two laboratory
  lights. At both reported positions the collider covered its pivot but
  the single-point query selected the terrain chunk first on both clients.
  This can lose real damage before destruction. The historical packets
  lacked identities, so they cannot prove each target's lifetime at receipt.
  Static buildings now use their exact mount and prefab. A late hit for a
  known destroyed target cannot redirect to a neighbour.
- Repeat at depth 11 with one player cutting the ceiling light at (317, 250)
  and the other cutting the wall light at (379, 177). Both copies of each
  fell from 50 to 35 and then 20. Deactivating the host's light did not
  block the second hit. Temporarily withholding the other light's identity
  queued one health write on the guest. Binding it drained the queue and
  applied 20. Two further strikes each removed the lights and produced two
  loose bulbs on each client. An additional guest hit sent after destruction
  produced no new drop or unresolved-target warning. Both lights remained
  gone and both bulbs remained present on rejoin.
- These checks used two isolated Direct IP clients based on b037da708,
  plugin F6D8ECC71983, adapter 3F8F5D98CB2A, runtime D73E37ACA7A5 with
  396 verified patch targets. The build and 400 focused tests passed.
  The follow-up diagnostic now prints coordinates, prefab and committed
  health instead of the message type name.
- **38, flying blades.** The flying trap is the fan. The fixed saw does
  not propel itself. Before the fix a single command created a fan with
  different initial speeds (2.50 and 4.82). Independent lift and recoil
  put it near (16, 488) on the host and (28, 508) outside the guest's view.
  Synchronizing broken blades alone could not keep the housing visible.
  The host now controls takeoff and motion. Each client still tests wounds
  against its own body. See [fan motion](../../design/game/traps-and-events.md).
- Direct IP, same retail build, Release acceptance based on 14d719d60.
  Both installs matched plugin 5F2055A2A1EE, adapter B931C51AB16F and
  runtime BF0EEFC19A48. Spawn a fan, move the host out of view, remove
  the support and watch from the member. The guest rendered blades on
  326 sampled frames, then saw the fan leave the view. Across 500 guest
  frames paired with a preceding host frame at most 45 ms older, median
  separation was 0.32 units and p95 was 2.14. Fast turns can still differ
  for several frames. Both reached (48.37, 428.46) at 258.87 degrees.
  Returning to the area and rejoining showed one fan on each client.
  A structural blast removed it on both, including after another join.
- After moving the two hazard messages to their own channel both clients
  matched 0086A0127C1A, A8C9B2859DA6 and 8F2F9BEDE8DC respectively
  (397 patch targets). At internal depth 2 both saw seven generated fans.
  The fan seated at (525, 124) lifted in the guest's view with the host
  absent. Rejoin retained all seven and placed that fan at (19.54, -410.70)
  on both. Breaking one blade left one on each. On a different fan the
  native cutter broke the support, reduced health from 500 to 350 on both
  and finished the moving fan in three more hits. After three removals
  and re-entry the same four mounts remained. The world command refusal
  after skipping a depth is tracked [separately](../todo/cargo-layer-lifetime.md).
- Release build, 9,051 functional tests, 1,010 normative checks and
  format passed. The first full run after the split exposed three stale
  documentation checks and one launcher pipe timeout. The documentation
  now identifies the channel and its recovery policy. The launcher test
  passed in both subsequent normative runs without a code change.
