# World backdrop colour across peers

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Historical feedback

## Design

[World generation and layers](../../design/game/worldgen-and-layers.md) in `docs/design/game/worldgen-and-layers.md`.

## Expected outcome

Check whether the host and members see the same distant backdrop through
air where there is no opaque background block. A possible historical colour
difference still needs confirmation. The subject is the scenery behind the
background layer, distinct from block textures or the colour of a block.

Compare the underlying scene colour at the same place and time. Separate
world generation and random choices from illumination, camera effects and
local display preferences. If a world-specific colour is chosen independently
on each peer, make that choice consistent for everyone without disturbing
other random sequences. Preserve local colour adjustments and natural changes
in lighting.

## Run sheet

On first entry, returning to a running world, moving down a layer and
continuing a save, compare the same open cell on both peers. Check the
distant sky and rain, the native chunk sprite, its local tint and the
separate background tile. A player's display adjustments, transient
lighting and the personal story cue on the ascent must remain local.

On the stock build the wall holes use the sky material. Initialization
picks the gradient position and rain before the shared generation stream
starts. Keep one sample of the initial run state with the run, including
when the terrain state advances. Evaluate the existing gradient and rain
threshold before terrain generation. Leave the native calls in place so
other consumers get precisely the same random sequence. No per-frame
colour updates, new controls or changes to background blocks are needed.

- [x] Trace the current backdrop selection and rendering paths. Verify whether shared state already covers colour and record the evidence even if no fix is needed.
- [x] Compare host and member state and visible scenery through air under matching conditions. Include new worlds, layer changes, late joins and a restored world.
- [x] If differences are confirmed, correct the cause and repeat the affected comparisons. Check that opaque blocks, local visual settings and unrelated world generation remain unaffected.

## Result

The difference was real on native build `27388784`. With
`0.1.0+708f1d6bab8a26900c09c6c91ed13492c54fda37-dirty`, both
clients saw air at (512, 1018), no background tile and the same
`rockBackground` tint (`808080`). The sky material on the wall
holes was grey (`D6D6D6`) and dry on the host, yellow-green
(`DDE5A6`) with rain on the member. `WorldGeneration.Start` draws
both before the existing terrain reset. No subsequent ordinary
layer establishes a shared value. The ascent deliberately chooses
a personal colour from the scarf check and disables rain.

The first four bytes of the original host state now supply the
[run sample](../../architecture/protocol.md) in `WireRunState`
field 18. The kernel preserves it across layer advances. The
adapter writes only the native field and the two shader inputs
before resetting the original generation stream. Native calls,
wall placement, display preferences, editable tiles and the
ascent branch are unchanged. The three failing layer, late-join
and save checks passed with the fix. All 2,560 focused tests passed.

### Paired check

Run `world-backdrop` in an isolated new session. Both peers
loaded `0.1.0+9374e871a4d5ad38d9cc31f4b3dca8a4e2312482-dirty`
and verified 376 targets. The adapter, runtime and protocol SHA-256
prefixes were `C91179BB7515`, `8151E6F0C0EE` and `78467620DB00`.
A dry run retained `5987A6` from the first rock layer through
reconnect, descent to the soil layer, save and Continue. Both sides
counted 103 openings on the initial layer and none on the next.
The local tint matched each client's own setting throughout.

The sampling camera uses the native sprite, transform and material
on a temporary copy. Its control changes only the sky colour. Pixels
behind solid foreground are excluded. The native screen pass also
ramps brightness after generation (`PlayerCamera.cs:3370`). Earlier
captures taken during entry produced different brightness even on
the same host at the same spot. The comparison now waits for the
end of that ramp.

A second world retained `6D42B1` and rain on both peers across
all four steps. In the final matched-exposure check (both 1.0),
the same hole at cell (520, 504) showed `7B9CA0` in both materials.
On the 96 by 96 render, 213 pixels responded to the
control on both peers and 6,217 wall pixels did not change.
The mean RGB of the responsive pixels was (71, 80, 81) on the
host and (72, 79, 82) on the member. The shared world choice
leaves the light and animation on each camera free to vary.

After re-entry the same counts produced (75, 83, 84) and
(76, 83, 85). The material remained `7B9CA0` with no rain on
both sides of the next layer and Continue. No errors were logged.
Each peer logged 512 existing native sprite-tiling warnings on
soil generation and replay. Other warnings concerned the sample
item, inventory projection and snapshot recovery, plus departure
and an old epoch during the restart. This check covers the shared
backdrop only. The ascent rule was checked in source. The solution built
cleanly. All 8,410 functional and 948 normative tests passed, as
did the solution format check (with a workspace loading warning).
