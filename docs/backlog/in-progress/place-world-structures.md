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
child with a native entity prefab uses that prefab on the receiving side. A non-addressable helper, including one
with an empty ID or the synthetic ID `background`, uses a private replay address made from its parent resource and
direct-child index. The existing entity creation and persistence channel then recreates that exact authored helper
on peers and after Continue. This is needed because some helpers carry renderers and colliders even though they have
no independently loadable entity prefab. Native generation writes these site maps to the foreground grid. The
command does not invent a background map. It also does not repeat the surrounding random geology or separately
rolled ambient loot used by some procedural generation routines. Those steps are context for world generation, not
serialized parts of the reusable prefab.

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
- PASS — `NativeStructureReplayAddressTests`: 8/8.
- PASS — `dotnet build CasualtiesUnknownOnline.slnx --no-restore`: zero warnings and errors.
- PASS — Acceptance recipe language gate: 8/8.
- PASS — normative gates: 948/948.
- PASS — product tests: 8,425/8,425. An earlier full run hit the existing 12-second MusicShare stream timeout, and its focused three-case rerun passed 3/3 before the final complete product run passed.
- PASS — `dotnet format CasualtiesUnknownOnline.slnx --verify-no-changes --no-restore`.
- Live run on `0.1.0+57bae7a482d49dd5a6800fa1d252cc551e26f3f1` exposed that the guest could not materialize BioContainer's `background` helper through its synthetic entity ID. A follow-up catalog check showed that this and other helpers carry renderers, and the Lifepod background also has five colliders. The attempted omission was rejected before it could be accepted. The current fix identifies those children by parent resource and direct-child index, then sends them through the existing runtime entity creation path.
- The first corrected-build run did not invoke the command: its acceptance-only fit search was limited to a narrow upper-layer band and found no empty footprint. The search was expanded across all valid origins in the current layer.
- The first full-layer run placed the BioContainer and matched its map and ordinary entity groups on both clients, then confirmed that an occupied repeat was refused. A later run counted the parent-replayed `background` child on both clients (one expected and one observed) and reconfirmed the refusal. Its health step then failed because the fixture looked for `PatchBridge` in the Runtime assembly instead of GameAdapter. That assembly lookup is corrected; health, save/continue and late-join checks remain pending.
- Live native-resource, peer, duplicate-placement, damage, save/continue and late-join checks remain pending on the corrected implementation.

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
