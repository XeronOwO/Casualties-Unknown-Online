# Placing complete structures by command

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Follow-up

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`
and [world generation and layers](../../design/game/worldgen-and-layers.md)
in `docs/design/game/worldgen-and-layers.md`.

## Expected outcome

An authorized operator can find a building by name and place the complete
structure at a chosen point. Everyone sees the same layout and can use its
contents. Single props and hazards remain easy to create with `spawn` or
`summon entity`. A whole building can also contain terrain, background tiles,
fixtures, items and actors.

## Current coverage

The native console spawns an Item or BuildingEntity. CUO also supports
editing and copying blocks. Neither operation creates an entire named site.
Native `WorldGeneration.WorldGenerateStructures` places tilemaps and their
contents separately. Examples include a steel bridge and a medical building.
Review the actual catalog, generation rules and mod structure definitions
before choosing command syntax or deciding which sites are safe to place.

## Command direction

Use `/place` for a complete building. Compare `/place structure <id>`
for a generated site with `/place template <id>` for a specific layout.
Offer the distinction only where it corresponds to a real choice in CUO.
Keep simple placement short and supply positions, catalog completion,
clear defaults and localized errors. Evaluate rotations, mirrors, integrity,
repeatable seeds and neighbor updates against CUO's 2D world. Transform
supports, attachment points, orientations and contained objects together.
Partial placement must not leave floating props or duplicate rewards.

Evaluate structured state for templates, including the existing SNBT parser,
schema completion, validation and the difference between template data and
command overrides. Document what each option can express and why any
unsupported options are omitted. Resolve randomness on the host. Check the
same decisions across peers and through the save cycle.

References for comparison are Mojang's Java Edition snapshots 22w18a
(`place`), 23w31a (stored structure data) and 25w02a (strict placement).
The Java template command takes named positional options. Its saved data
format alone does not imply a general inline NBT argument.

## Run sheet

- [ ] Inventory structures, including multi-part sites. Distinguish decorative content from unique objectives and progression effects. Document any exclusions and their reasons.
- [ ] Add discoverable names, positions, localized help and actionable refusals. Check host and member permissions, bounds and occupied destinations before placement. Leave the world intact on refusal.
- [ ] Verify complete placement, interaction, damage, late join and save restoration on both clients. Check that contents and rewards appear once and that normal generation stays intact.
