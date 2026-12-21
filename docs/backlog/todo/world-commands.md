# Coordinates, debug information and world commands

- Status: Todo
- Priority: Medium
- Source: 2026-12-20 follow-up to [one command channel](../in-progress/direct-commands.md).

## Design

Use [console mechanics](../../design/mechanics/console.md)
(`docs/design/mechanics/console.md`) for target parsing, completion and
the distinction between submitting input and authorizing a world change.
Use [world generation](../../design/game/worldgen-and-layers.md) for the
map baseline and layer transitions.

## Current evidence

`TravelCommands` accepts player destinations and finite world-space coordinate
pairs. Coordinates can target the executor or a selector group; relative
coordinates are evaluated from each selected player's own position. The
Minecraft-style block-cell conversion, `cursor`, and offering both coordinate
values as one live completion remain open here. Check the native
`WorldGeneration.WorldToBlockPos` and `BlockToWorldPos` conversions: they use
the map half extents and cell centers. No direct F3 key reference was found in
the inspected game source or CUO. Check actual bindings and conflicts in the
game before choosing a key.

## Scope and checks

1. Use one block as the unit. Define the origin, integer cell boundaries,
   negative fractions, offsets, centers and precise positions once for
   commands, suggestions and the debug display. Test round trips at both
   map edges, not just at the origin.
2. Accept `/tp <destination>` and `/tp <targets> <destination>`, also as
   `/teleport`. Destinations include a player, `cursor` and an X Y pair.
   Resolve the cursor on the issuing client, including when a guest issues
   the command. Check reserved words against quoted names and selectors.
   Tab inserts both integer coordinates from one candidate.
3. Prefer F3 when available. Show precise player and cursor positions and
   their matching block cells. Consider layer number, name and modifiers.
   F3+C copies a runnable self-teleport command with precise coordinates;
   verify pasting it restores the same point without toggling the display.
4. Review the current Minecraft command list using authoritative references
   such as the Minecraft Wiki, then compare with the native game's verbs.
   Select further commands by what new play or building they enable. Record
   the edition and version used. Do not constrain the review to these examples.
5. Reuse the namespaced resource catalogue model for blocks. For `/fill`,
   move the pointer to one corner, type a space, Tab the pair, then repeat
   at another corner. Pick a block and submit. Check both corner orders,
   a single cell via `/setblock`, layer boundaries, foreground versus
   background and undoing mistakes with another edit. Choose consistent
   names for the background operations; `fillbg` is only an example.
   Check permissions, bounds, both peers, late join and save/reload.
6. Optional: refresh only the live coordinate candidate every frame.
   Move the camera or player under a stationary pointer. Committed pairs
   must stay fixed. Check completion selection, frame cost and allocations.
