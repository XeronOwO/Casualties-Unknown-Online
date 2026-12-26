# Mercenary route supplies

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Issue 6

## Design

[Layer advance](../../design/mechanics/layer-advance.md) and
[world generation](../../design/game/worldgen-and-layers.md).

## Expected outcome

Two capsules in a two-player world may be intentional. Establish how many players can actually complete the mercenary route and what a complete set of materials requires before changing generation.

## Route and supply decision

Both players can finish independently. The [ending checks](../done/individual-mercenary-ending.md)
covered two scarf holders as well as each mixed assignment. On December 26
both players reached the first-layer trigger. The host accepted two separate
capsules, one from each peer. Each produced a scanner when destroyed.
One scanner activation unlocks the recipe for the group. Further activations
give no additional unlock or experience.

The recipe consumes an ordinary scarf, a circuit board in at least 90 percent
condition and one of each of six chips. Both ordinary materials have their own
repeatable recipes. The six mandatory chip sites at depths 1, 2, 3, 4, 6 and 8
each provided only one chip to the whole party. Keeping one scanner per
eligible explorer alone would leave later players without a craftable set.

Keep the existing native capsule trigger. At each new active route site,
provide one copy of that depth's chip for each participant, including players
entering the layer. The shared site stays visible to scanner holders until
the last copy leaves. Players can divide or trade materials without personal
pickup locks. A restored or late-joining client sees the remaining stock.
Rejoining never replenishes a visited site. Players joining after a layer
was left behind need supplies from teammates.

## Pickup and physics

Use the native buried position and the native freeze for the whole stack.
A player clicks the chip they can see. Each successful pickup exposes the
next chip at the same spot, with the normal reach, line of sight and free
slot checks. Adding players must not multiply collision contacts, brighten
the sprite or make a second chip selectable through the first. Once picked
up, a chip behaves like any other carried item, including when dropped.

On December 27 the first two-client check selected a different overlapping item than the
scanner tracked. Spacing the chips inside one block left too little room as
party size grew. A second check also exposed a distinct late-join path:
the guest bound the remaining chip but retained the original scanner
position. The first two Game Adapter builds had SHA-256 prefixes
`A82E0D9E9106` and `E520F175104A`. A loose chip dropped during the check counted as site stock in
the probe. Count only chips that still have their native site lock.

## Run sheet

- [x] Trace all required parts, consumption, eligibility and completion in solo and multiplayer runs. Check entry, restoration and duplicate creation.
- [x] Keep one full set per player if each can finish independently. If the route is exclusive, fix surplus sets and verify the limit.
- [x] Check a large stack with native physics, confirm that one chip can be hit at a time and verify promotion, saving, rejoining and final pickup on both peers.

## Verification on December 27, 2026

Passed. Run `mercenary-route` with a fresh, isolated direct-IP pair.
Both clients loaded `0.1.0+8746a3af1dc4cb28c563c8cd1bd8c0f1b6ec447b-dirty`
with all 372 patch targets verified. All 58 deployed files matched the
build. Final Game Adapter SHA-256
`8387EDE761F4CBA1C6A26B281090B876259731BEEAACFBEDA378CA4A8D3D6C06`.

- Start with a scanner and stage native eligibility on the guest. Only the
  guest gained experience and saw the crafting panel. Repeat use gave no
  further reward. Both knew the recipe after saving and continuing.
- At depth one the host and guest reported the same two distinct IDs at one
  position. Both copies were frozen. Each client showed one enabled sprite
  and one enabled collider. Both scanner icons worked, and dropping the host
  scanner hid only the host icon.
- Place the host at the site, query the Item layer at the collider centre and
  call the native pickup without forcing it. Both peers tracked the second
  ID at the same position. Save again, continue and reconnect the guest.
  Neither client gained a replacement. The guest picked up the remaining
  chip through the same checks. Both clients then had zero locked chips,
  no native target and no scanner icon.
- In the host game, load 32 separate regeneration chip prefabs at a single
  test point. Apply native locks and register the copies in reverse order.
  The collider measured 0.75 by 0.5 world units. Each of 32 physics queries
  hit just the next ID. Removing the last one left no hit or marker.
  This checks promotion and hit testing in one frame. It does not simulate
  32 connections or concurrent inputs.
- The solution built cleanly. All 243 focused tests and 948 normative
  checks passed. Scoped format verification passed with a workspace load
  warning. `MercenarySuppliesTests` covers all six depth and ingredient
  pairs, solo play, large parties, joining, duplicate membership and absence.
  The live check covered the first site. Capsule drops and individual
  endings rely on the separate observations above.

The 178.5-second case recorded 521 host and 519 guest warnings, with
512 sprite tiling messages on each side and zero in-case errors. Other
warnings included sample content, one character report timeout on the
first save, connection turnover and guest custody checks. Neither chip ID
appeared among the reported mismatches. The sandbox guest logged two Steam
initialization errors before the case. The run used direct IP.
