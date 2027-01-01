# World modifiers

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 7, 8

## Design

Make modifier changes reversible and place notices in the lower screen area.

See [`docs/design/mechanics/console.md`](../../design/mechanics/console.md).

## Player outcome

A player with permission chooses a modifier and can turn it on or off
without leaving the layer. Repeating the same choice should leave the
effect stable. Other players and later arrivals see the state the host
accepted. Ongoing hazards must stop when disabled. Distinguish clearing
an ongoing effect from undoing changes that already happened to the
world. Existing water, player work and unrelated effects need protection.

The notice should remain readable below the centre of play without
covering the character. Verify a single change, several in sequence,
and the next layer. Recheck active rules and effects on reconnect.

## Run sheet

- [x] Give all 19 native effects an explicit off choice. Restore each player's chip state after a solar flare and ignore repeats.
- [x] Use the native lower alert area for both directions. Check the on-screen position at two canvas scales, repeated changes and a new layer.
- [x] Compare initial flood placement independently of existing water and subsequent simulation. Test a returning member.

## Decision

Use `/applylayermodifier <index> [true|false]`. The index suggestions show
native names. The short form enables the effect. A host decision retains
the original generation draw for reconstruction. The current layer keeps
one choice per independent effect or shared native slot. A second enable
does not overwrite a personal chip baseline, roll gravity again or grant
another mood change. Fog and rain can overlap. Mutually exclusive
temperatures and moods replace one another.

Turning a modifier off ends an ongoing effect. Existing items, creatures,
water and ore remain in the world. Clearing a dry pass does not reconstruct
a previously drained pool. Normal terrain edits and liquid simulation keep
running. The host supplies the exact added-water cells to active and
returning players. A cell already containing another liquid or a solid
block is protected. No additional creature or item roll runs on reentry.

## Evidence

The old command called the native centre alert and sent the same index
to independently randomized worlds. The first live count after moving
placement to the host found 222 extra barrels and 43 extra doses on
the host alone. The native distribution hook had classified runtime
placements as generated map copies, suppressing their spawn reports.
Restrict that marker to generation.

Run `layer-modifiers` on a fresh Paradise IP pair. Both isolated clients
used Release Acceptance `0.1.0+d7f0e2842fe97edccef13faf1bb7edcabd009b35-dirty`
with Casualties Craft. The host and guest matched all 61 files and
verified 388 patch targets each. Final plugin, adapter and runtime
SHA-256 prefixes were `5A95CD01A43C`, `8122A69872A9` and `28B90A601BEB`.
The case passed on both peers.

- Duplicate solar activation retained its revision. Disabling restored
  both individual chip states. Temperature, humidity effects, special
  light, oxygen, infection risk, earthquakes and mood followed the
  selected slots. Gravity matched at -38.5818672 through reentry and
  returned to -55 on both clients.
- Both peers and the returning guest read the same 83,681-cell footprint
  (SHA-256 prefix `CBC4DE9D4A2D`). The host filled all of them. The
  guest filled 83,661 with 20 already wet. After reentry it filled
  81,829 with 1,852 already wet. No target cell was blocked. This
  verifies the operation, not equal fluid totals at different times.
- Compare scene counts before activation and after disabling. Both
  clients had 215 barrels, 48 doses, 345 crawlers and 1,269 ore cells,
  against an initial 0, 1, 25 and 264 respectively.
- On the preceding placement build (adapter `3654FB50FFD6`, same
  alert code), the host at 1280 by 770 and guest at 1024 by 600 showed
  the whole alert at 14% of screen height from the bottom. Canvas scales
  were 0.713 and 0.556. With solar and oxygen active, descending one
  layer cleared both overrides and restored normal chips and stamina
  on both sides. The native layer title still appeared in the centre.

The original negative tests caught missing off suggestions and the
old owner instruction route. Release build, 9,006 functional tests,
1,010 normative tests and solution formatting passed. No Steam relay
or impaired link was exercised.
