# Spent hazards in checkpoints

- Status: Todo
- Priority: High
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/mechanics/world-interaction.md`](../../design/mechanics/world-interaction.md)

## Observations on `97b841330`

A guest applied the cave tick event and later reported a clamp that reached the host. Subsequent checkpoints could no longer match the nest five times and the bear trap three times. Native removal, destruction and missing placements have different consequences. The warnings do not prove a live trap was missing.

## Player outcome

A member entering a cleared area finds an empty nest site. A clamp
keeps its closed or released appearance until destroyed. Repeating
a repair must never play an old cue, shake the view, catch a limb
or transfer the effect to a neighbour. An active trap missing from
the member's layout must still be repaired or reported.

The native nest destroys its component after spawning and removes
the object after ten seconds. The native clamp keeps its activated
flag on release. On the observed clamp, the guest recorded scrap
from a block break 51 ms later. The host recorded support loss at
the same mount 9 ms after applying the clamp. The checkpoint
rounded both families to cell centres and retried a radius search.

## Run sheet

- [x] Trace consumption, layout snapshots, destruction and restoration for the affected families. Distinguish satisfied absence from real divergence.
- [x] Verify repeated checkpoints and late join cannot rearm, replay damage or sounds, affect a nearby trap or hide an actually missing active placement.

## Verification on 2026-12-27 UTC

Three tests first reproduced the same-cell mismatch. Live reports,
kernel facts and layout reconciliation now share the exact mount.
The release supersedes the clamp at the same point. A consumed
nest can already be gone. An absent bear trap is explained by an
empty seat or a matching destroyed building. A guest waiting for a
supported trap leaves the write to layout materialization. A live
event with no exact placement or a missing active prefab is reported.

The solution built cleanly, 609 focused tests and 186 selected gates
passed, and changed C# files passed format verification. The placement,
race and checkpoint tests distinguish same-cell neighbours, duplicate
reports, separate releases and a different building's destruction.

Repeat `spent-hazards` with a fresh owned direct pair. Both clients ran
`0.1.0+20c93a9c7650a43330f7cac56c8760bdd1fa4a75-dirty` with 375 patch
targets verified. Installed SHA-256 prefixes were `D482E9A9B658` for the
plugin, `1E0C6815539D` for the adapter and `911DDDA34639` for the runtime.

- A missing active bear trap appeared on the guest. Its clamp and release
  reports reached the host. Three repairs and a rejoin kept the final
  sprite and spent flag together on both clients without attaching a limb.
- A seeded hatching record removed its local copy. The live nest one
  eighth of a unit away stayed active and unique on both sides. The
  unsupported site remained empty. No misplaced hazard diagnostics.
- The fixture used native prefabs and seeded past events. Sound, shake
  and damage suppression were checked in the snapshot code. The native
  injury and hatching routines did not run during the check.
- No case errors. The host logged one custody and two disconnect
  warnings during rejoin. The guest logged one example item warning.
  After acceptance the formatter required omission of an inferred
  generic argument. The resulting call targets the same method.

## Reopened after the January 1 log review

- [ ] The host applied a guest-triggered crystal mimic. The guest first
  recognized the consumed effect. On seven later checkpoints the same
  location yielded one missing entity and six copies unable to carry
  that effect. Each retry materialized another medium crystal there.
  Reproduce the transition from a live mimic through consumption, removal,
  the next two checkpoints and a late join. Compare the effect type,
  identity and object count before and after repair. Keep genuinely live
  crystals repairable. A spent effect must never recreate loot, repeat
  its cue, replace a neighbour or start an endless repair cycle.
