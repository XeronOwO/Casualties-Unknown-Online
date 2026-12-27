# Place reusable native structures by command

- Status: Done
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
`BuildingEntity` children, and `DOSPAWN` children at their authored offsets and rotations. Every placed building
child uses a private replay address made from its parent resource and direct-child index, plus the placement cell
and creator identity in its runtime creation key. This keeps even ordinary native-prefab children addressable with
the same identity after Continue, while also covering helpers with an empty ID or a synthetic ID such as
`background`. The child is materialized from the authored parent resource on each peer. The placement fact carries
the creator identity through the archive, so saved health, open state, and durable trap facts still name that child.

In this ticket, saved-world Continue means loading an existing CUO save from the main-menu save list. It reconstructs
the layer recorded in that save before play resumes.

Each successful placement is recorded as a layer-scoped world-entity fact. Saved-world Continue restores the saved map through
the world-block path, restores world items through the item archive, then rebuilds only the authored building
children before applying their saved state. Loading the saved world discards the old runtime registrations and native instances as
part of regenerating the layer, then registers the newly created instances from the saved placement facts. It does
not preserve an entity instance across layers. It does not rerun `DOSPAWN` hooks because those one-shot helpers could
create duplicate loot whose resulting item rows are already in the archive. Native generation writes these site
maps to the foreground grid. The command does not invent a background map. It also does not repeat the surrounding
random geology or separately rolled ambient loot used by some procedural generation routines. Those steps are
context for world generation, not serialized parts of the reusable prefab.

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
- PASS — `dotnet format CasualtiesUnknownOnline.slnx --verify-no-changes --no-restore`.
- PASS — product tests: 8,427/8,427 with `DOTNET_PROCESSOR_COUNT=2`. This limits the parallel test workers and the time-sensitive MusicShare streaming cases passed inside their 12-second cancellation window.
- Live run on `0.1.0+57bae7a482d49dd5a6800fa1d252cc551e26f3f1` exposed that the guest could not materialize BioContainer's `background` helper through its synthetic entity ID. A follow-up catalog check showed that this and other helpers carry renderers, and the Lifepod background also has five colliders. The attempted omission was rejected before it could be accepted. The current fix identifies those children by parent resource and direct-child index, then sends them through the existing runtime entity creation path.
- The first corrected-build run did not invoke the command: its acceptance-only fit search was limited to a narrow upper-layer band and found no empty footprint. The search was expanded across all valid origins in the current layer.
- The first full-layer run placed the BioContainer and matched its map and ordinary entity groups on both clients, then confirmed that an occupied repeat was refused. A later run counted the parent-replayed `background` child on both clients (one expected and one observed) and reconfirmed the refusal. Its health step then failed because the fixture looked for `PatchBridge` in the Runtime assembly instead of GameAdapter. That assembly lookup is corrected; health, save/continue and late-join checks remain pending.
- The pre-restore live run on `3e09897e3` confirmed identical maps and all eight BuildingEntity groups on host and member, refused an occupied repeat without changes, and synchronized damage. Loading that saved world from the main menu kept the map but lost the placed children. Clearing the old runtime instances during regeneration is expected. The saved layer still needs its placed contents recreated. The restore implementation records placements in the kernel world-entity domain and archive, assigns stable parent-resource child identities before activation, rebuilds those authored building children after saved-world load, and restores their saved health/open/trap facts. World items still restore through their own archive rows. No entity instance is intended to persist across layers.
- Once the clients passed window verification, another Acceptance launch exposed a production composition cycle before a usable CUO session could start. The native structure placer depended on `ICommandBlockAccess`, whose `WorldBlockCatalog` also resolves the mod-owned content catalog. Resolving that path constructed `ModService`, which requires the `GameAdapter` that was itself being constructed. The fix adds `IWorldBlockWritePort` as a lower-level seam. Both the command catalog and native structure placer use it for live block writes, so structure placement and restoration no longer resolve the mod catalog while constructing `GameAdapter`. A focused composition contract test pins that dependency boundary.
- The acceptance launcher also failed its initial window check because the native startup hook positioned new windows but did not constrain their size when Unity ignored the requested launch resolution. The acceptance-only settings profile now applies the requested windowed resolution at startup and after the game's settings application. This is test-harness behavior and does not alter player display settings outside marked acceptance launches.
- PASS — focused `NativeStructureCompositionTests`: 1/1.
- PASS — full solution build after the dependency and acceptance-launch fixes: zero warnings and errors.
- PASS — normative gates: 948/948.
- PASS — product tests with `DOTNET_PROCESSOR_COUNT=2`: 8,428/8,428. The first unrestricted run had one time-sensitive MusicShare cancellation; the bounded-worker rerun passed the full suite.
- PASS — `dotnet format CasualtiesUnknownOnline.slnx --verify-no-changes --no-restore`.
- PASS — focused two-client Acceptance case `place-structure` on game build `27388784`, mod `0.1.0.0`, artifact `0.1.0+2a1d127087d5365638e828bfd8d6898a63834619-dirty`. Deployment verification matched the built files. The catalog probe checked all 14 reusable resources, found usable maps and replay paths for their active contents, and found no direct `DOSPAWN` helpers in this catalog. The host and member matched BioContainer's map and eight native building groups, refused an occupied repeat without changes, and synchronized building damage. The case also placed a RestSpot with its authored `epda` item and verified one matching item on both clients. After loading the saved world from the main-menu Continue entry, the host retained both placement facts, both maps and all contents, including the single saved item and the damaged building health. The member then joined that restored run and matched both structures and the item. Case duration was 49.2 seconds; host warnings 4, member warnings 2, and errors 0 on both clients. The report verdict was PASS.
- Task-output audit — seven superseded or failed acceptance directories without world archives, backup files, dumps, or partial files were recycled after their evidence was summarized here. Three task-owned directories containing generated world archives and backup copies were preserved. No partial or dump files remained. The acceptance install was idle after the run.

## Run sheet

- [x] Inspect the native generator paths and record the reusable catalog and special-case exclusions.
- [x] Choose the single `structure` command group because CUO has fixed native prefabs rather than saved templates.
- [x] Confirm every catalog resource loads, has a usable map, and contains no tile outside the live block palette.
- [x] Verify representative placed maps and direct building/item children on host and member, including a building state change.
- [x] Verify an occupied repeat is refused without changing map cells or duplicating contents.
- [x] Verify the placed map and contents after loading the same saved world from the main menu, then have a member join the restored run.
- [x] Run focused command tests, the affected build and suites, and format verification.
- [x] Deploy the verified build and run the focused live case. Record build identity, per-client evidence, and limits.
- [x] Recheck the diff, references, English-only ticket text, and clean task-owned acceptance output while preserving world archives and backups.
