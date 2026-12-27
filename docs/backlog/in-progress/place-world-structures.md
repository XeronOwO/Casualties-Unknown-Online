# Place reusable native structures by command

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Follow-up

## Player outcome

An operator can type `/place structure <id>` while pointing at the place where the site should begin. Tab offers the
available structure names. The issuing player's pointer is the default position. A numeric position, `player`, or
`random` can be supplied when that is more convenient. The host places one complete authored site, and every member
sees its map and native contents. Repeating the command at the same footprint is refused without changing the site.

## Design decision

Minecraft Java's `/place` command is a useful model for separating natural features, structures, jigsaw assemblies,
and saved templates. The official 22w18a snapshot introduced feature, structure, and jigsaw placement. The 22w19a
snapshot added saved template placement. CUO has reusable Unity resources used by the game's own world generator,
but it has no saved structure-template store, jigsaw pool, or general feature placement API. CUO therefore exposes
the concrete resource operation as `/place structure <id> [position]` instead of presenting unavailable categories.
The current item-state SNBT parser cannot describe a Unity scene prefab, its child components, offsets, and
rotations, so inline SNBT is not part of this command. Java template placement also offers rotation, mirroring,
integrity, and a seed for randomized degradation. CUO has no authored transform map for directional blocks and
attached game objects, and its reusable resources have no template integrity or seed model. Java's `strict` option
suppresses block updates and shape updates. CUO needs its normal native write path to update collision and gameplay
state, so this option has no equivalent here.

The command copies the selected resource's authored foreground tilemap and its active direct `Item` children,
replayable `BuildingEntity` children, and `DOSPAWN` children at their authored offsets and rotations. A building
child is replayable only when the existing native entity catalog can recreate it on another client. Some site
resources contain helper components with empty IDs or a synthetic ID such as `background`, but no separately
loadable entity prefab. Sending those through the normal runtime entity channel leaves the host object in place
and logs a failed guest materialization. Placement leaves those non-addressable helpers out. The live catalog check
also rejects any such helper that carries a renderer or collider, so visible or physical content cannot be silently
dropped. Native generation writes these site maps to the foreground grid. The command does not invent a background
map. It also does not repeat the surrounding random geology or separately rolled ambient loot used by some
procedural generation routines. Those steps are context for world generation, not serialized parts of the reusable
prefab.

Placement keeps the native asset's authored orientation and full tile layout. Rotation and mirroring would need
consistent transformations for directional block IDs, physics, child objects, and their attachment positions. A
tilemap may have an integer-cell local translation relative to its prefab root, which placement preserves. Rotated,
scaled, or non-grid-aligned tilemap transforms are refused before world mutation because the native block grid
cannot represent them safely.
Integrity, seeds, and placement animation have no matching authored-template behavior here. Placement is
deterministic on the host. Every authored tile cell, including explicit air cells, must fit inside the current layer
and be empty before anything is written. Validation refusals leave the world unchanged. A write failure attempts to
restore changed cells and reports if rollback or its peer update is incomplete.

## Reusable native catalog

The first catalog follows fixed sites used by native world generation. Its IDs are:

- `casualties_unknown:biocontainer`
- `casualties_unknown:brickloot`
- `casualties_unknown:cratepod`
- `casualties_unknown:crystalspawnplatform`
- `casualties_unknown:lifepod`
- `casualties_unknown:lifepodcollapsed`
- `casualties_unknown:longcorridor`
- `casualties_unknown:medicalbuilding`
- `casualties_unknown:minipod`
- `casualties_unknown:restspot`
- `casualties_unknown:steelbridge`
- `casualties_unknown:steelthing`
- `casualties_unknown:woodcross`
- `casualties_unknown:woodhorizontal`

The starting pod is a run-start bundle with separate starting supplies. Chip sites and the blue-heart container
participate in progression and unique rewards. The end laboratory and tutorial structure are special scenes. They
are not exposed as reusable sites. `DustBig` is post-break debris rather than a placed site. Random ammunition and
biological drops around collapsed pods remain part of procedural generation and are not cloned with the pod prefab.

## References

- [Mojang Java snapshot 22w18a](https://feedback.minecraft.net/hc/en-us/articles/6095998423565-MInecraft-Java-Edition-Snapshot-22w18a)
- [Mojang Java snapshot 22w19a](https://feedback.minecraft.net/hc/en-us/articles/6189944134541-Minecraft-Java-Edition-Snapshot-22w19a)
- [Mojang Java snapshot 25w02a](https://feedback.minecraft.net/hc/en-us/articles/33310041339789-Minecraft-Java-Edition-Snapshot-25w02a)
- [Console command and coordinate rules](../../design/mechanics/console.md)
- [World generation and layer placement](../../design/game/worldgen-and-layers.md)

## Code verification

- PASS — `NativeStructureCommandsTests`: 7/7.
- PASS — `dotnet build CasualtiesUnknownOnline.slnx --no-restore`: zero warnings and errors.
- PASS — Acceptance recipe language gate: 8/8.
- PASS — normative gates: 948/948.
- PASS — the earlier full product-suite run passed 8,416/8,416 after a focused music/console rerun passed 40/40.
- PARTIAL — three subsequent full product-suite runs each passed 8,416 of 8,417 tests. Each had one existing `MusicShareTests.StreamingKeepsTheOpeningPageBoundariesAndTailInTheCorrectChannel` case cancel at its 12-second timeout. The focused three-case rerun passed 3/3 after each full-suite attempt.
- PASS — `dotnet format CasualtiesUnknownOnline.slnx --verify-no-changes --no-restore`.
- Live run on `0.1.0+57bae7a482d49dd5a6800fa1d252cc551e26f3f1` exposed a materialization mismatch. The host and member had identical BioContainer foreground cells (228/228) and all addressable children, while the host also created its nested `background` helper. The guest log records that `/EntitySpawn` could not create that ID because no prefab or template resolves. The run stopped before duplicate refusal, damage, save/continue, and late-join checks. The current fix filters through the native entity prefab catalog and the focused live case checks that excluded helpers have no renderers or colliders.
- Live native-resource, peer, duplicate-placement, damage, save/continue and late-join checks remain pending on the corrected committed build.

## Run sheet

- [x] Inspect the native generator paths and record the reusable catalog and special-case exclusions.
- [x] Choose the single `structure` command group because CUO has fixed native prefabs rather than saved templates.
- [x] Confirm every catalog resource loads, has a usable map, and contains no tile outside the live block palette.
- [ ] Verify one placed map and each direct native child on host and member, including a building state change.
- [ ] Verify an occupied repeat is refused without changing map cells or duplicating contents.
- [ ] Verify the placed map and contents through save/continue and a member joining the restored run.
- [x] Run focused command tests, the affected build and suites, and format verification.
- [ ] Deploy the committed build and run the focused live case. Record build identity, per-client evidence, limits, and repeat steps.
- [ ] Recheck the diff, references, English-only ticket text, and cleanup the task-owned acceptance output before closure.
