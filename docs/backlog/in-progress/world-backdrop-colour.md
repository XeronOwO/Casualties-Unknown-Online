# World backdrop colour across peers

- Status: In progress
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

- [ ] Trace the current backdrop selection and rendering paths. Verify whether shared state already covers colour and record the evidence even if no fix is needed.
- [ ] Compare host and member state and visible scenery through air under matching conditions. Include new worlds, layer changes, late joins and a restored world.
- [ ] If differences are confirmed, correct the cause and repeat the affected comparisons. Check that opaque blocks, local visual settings and unrelated world generation remain unaffected.
