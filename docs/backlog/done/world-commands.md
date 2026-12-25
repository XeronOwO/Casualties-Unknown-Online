# Coordinates, debug information and world commands

- Status: Done
- Priority: Medium
- Source: 2026-12-20 follow-up to [one command channel](../done/direct-commands.md).

## Design

Use [console mechanics](../../design/mechanics/console.md)
(`docs/design/mechanics/console.md`) for target parsing, completion and
the distinction between submitting input and authorizing a world change.
Use [world generation](../../design/game/worldgen-and-layers.md) for the
map baseline and layer transitions.

## Starting evidence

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

## Player flow and decisions, 2026-12-25

- In a running layer a host or guest may need a repeatable destination while
  exploring, talking or building. Use the same signed coordinates everywhere.
  Native `WorldGeneration.WorldToBlockPos` and `BlockToWorldPos` offset the
  origin by the integer half-size of the layer. The cell containing world
  position zero is (0, 0). Cell n covers [n, n + 1). Floor negative fractions
  before adding the array offset. Refuse the upper edge and anything outside
  the layer before the game's clamping setter. Integer teleport axes land at
  cell centers, decimals are exact, and ~ offsets use each subject's own body.
- `cursor` in a destination slot takes the issuer's precise pointer position
  at submission, before relay. A quoted "cursor" names a player. An explicit
  target can still use a name, unique id or selector. A player choosing a
  numeric id as both source and destination can use an explicit id selector
  to disambiguate it from an X Y pair.
- On the translucent console, the coordinate row is first when the cursor is
  over a valid cell. Tab commits both signed integers in one edit. Space advances
  to the next slot. A moving camera changes only the offered pair. Closed input,
  history recall and previously committed pairs stay untouched. Continue to offer
  player rows for travel, including the full selector path. A missing pointer
  removes the live row. Submitting cursor without a point fails locally.
- F3 is opt-in and starts hidden. A compact, read-only readout at the upper edge
  leaves the aiming area, item interaction and the bottom console available.
  Show the layer and precise position plus cell for the body and pointer. A fixed
  status area avoids a moving label over the cell being targeted. Hide it on
  modal surfaces, focus loss and loading. Restore on returning to gameplay,
  clear on leaving the session. Releasing F3 toggles it from either state.
  F3+C copies a round-trip self teleport and confirms success or failure without
  changing visibility or capturing the pointer. Never overwrite an active text
  edit. Respect user rebindings. C alone remains the game's craft key
  (`Settings.cs` and `PlayerCamera.HandleInput`). Test native conflicts on the
  installed build. No automatic display on another player's action.
- Use the same host cheat permission and session checks on native and slash
  submissions. Check negative edges, quoted names, aliases, distinct host and
  guest pointers, off-map failure, Tab selection and an exact copy round trip.
  Verify draw order and readability with the console closed and open, plus
  disappearance after closing. The edit-specific flow follows below.

## Command review and edit flow

The December 25 [Java Edition review](../done/direct-commands.md#java-edition-command-review-december-25)
supersedes the following initial comparison. It added edit modes on both planes and evaluated the full Java command list.

The initial review compared the native inventory in [console mechanics](../../design/mechanics/console.md)
with the [Bedrock stable command reference](https://learn.microsoft.com/en-us/minecraft/creator/commands/commands?view=minecraft-bedrock-stable).
The edition and documentation version used here are Bedrock, `minecraft-bedrock-stable`,
Microsoft Learn source revision `78d8ec804403f71fa1001a71bec40ad75853e06e`,
updated 2026-03-10. This identifies the list used, independent of the client build.

| Family reviewed | CUO decision |
| --- | --- |
| Travel, player effects, moderation, inventory, chat, game rules, saves | Use the existing host-authorized verbs, including the new destination grammar. Keep the original local console utilities. |
| Single placement and rectangular fills | Add `/setblock` and `/fill`. Use `/setblockbg` and `/fillbg` for the non-colliding decorative layer. |
| Clone, structure placement, location and tests | Select `/clone` and `/clonebg` to repeat a build. Snapshot the source before overlapping writes. Copy tiles only, keeping unique buildings, items, damage and occupants at their real locations. A reusable structure library needs a separate asset format. |
| Weather, time, movement controls, difficulty, camera, audiovisual effects, spawning | CUO already handles world time, travel, spectating, summoning and host policies. A direct copy of the other verbs would change native survival or client presentation without a requested game rule. |
| Execute, functions, schedule, script, scoreboard, tags and server management | Keep scripting in the Mod API and administration in the existing authority model. Do not add an alternate scripting runtime or a dedicated-server lifecycle here. |

Point at a corner and Tab the pair. Space then Tab commits the opposite corner.
The next slot offers tiles, or a third pair for the clone's lower-left anchor.
Corners are inclusive in either order. Relative edits use the issuer's host-known
position. Preview never writes. Before the first write check the entire source,
destination, layer, permission, tile binding and available change-table capacity.
Limit one region to 4,096 cells so an accidental long cross-map drag cannot
synchronously rebuild the whole world. Return the changed count or an actionable
refusal. Repeating with a replacement or `casualties_unknown:air` fixes mistakes.

The native foreground uses `worldBlocks` and the existing SetBlock support and
damage hooks. Native backgrounds are chunk sprites, with a separate crystal
decoration on one layer. Store one decorative tile overlay per edited chunk,
without colliders. Background air reveals the native scenery. Use the existing
world block facts with an explicit plane discriminator in the table, per-peer
baselines, snapshots, save rows and restore. A pending mining report only
protects the foreground. The same cell can carry independent edits in both planes.

## Implementation and acceptance

The coordinate math, issuer-side expansion, group validation, live Tab,
F3 display, craft-key filter and both tile planes are implemented. Focused
travel, console, block and persistence tests passed (677). The original
[command checks](../done/direct-commands.md) record the earlier aliases and their subsequent removal.

The owned direct pair on the e9c99f3bc development build passed the
`world-commands` case on 2026-12-25. All 54 deployed files matched the
build. The clients used the same staged game and the normal input handlers. The native craft key was C,
and F3 was free. Host and guest screens were 1280 by 770. Two fixture issues
preceded these readings. The hidden plugin host needs a resource lookup and
the landing capsule camera is clamped at the layer edge, so choose an empty
rectangle inside the guest's viewport.

| Task | Observation |
| --- | --- |
| F3, copy, travel and return | F3 opened and closed the readout. F3+C kept it open with crafting shut. The captured command `/tp 0.0 438.615448` returned the host from one unit away to exactly its original two floats. C alone opened and closed crafting. The exercise used virtual key reads and a process-local copy sink, leaving the desktop clipboard untouched. |
| Authorization and entry | A guest received the roster refusal before a grant. After the grant, Tab committed `-3 442`, `-1 443` and `cu:glass` on three presses. The readout and the console remained legible together above and below the central view. The issuer's own pointer took the guest to (−2.74999905, 442.75). |
| Edits and correction | Both clients read all six background glass cells, all six foreground wood cells after reversed corners, and independent air edits and one-cell clones. An off-map corner returned `edit.bounds`. The grant was revoked before reconnecting. |
| Reconnect and Continue | The same guest rejoined. A menu save held foreground 11 and background 7 at array cell (509, 954). Both peers read six of each after rejoin and again after Continue. |

The first screenshots exposed a conflict with the depth scale at the extreme
right. The adjusted build leaves 78 pixels at 1280 width and shows the same
one-based layer number as the game. Leave the native layer name and modifiers
on the game's introduction so the compact readout keeps both coordinates on
screen. With the input line open the guest saw `3 487 5 488` with the pointer
row at (5.250, 488.750) and cell [5 488]. The localized result named the guest as
the issuer of `/fillbg` and reported six affected cells. The host saw the local
copy confirmation on the same readout. The right edge, depth marker, native
controls and central play area remained clear.

The adjusted direct clients verified 366 adapter targets each. Both loaded
the same plugin (SHA-256 `A8C91752598A42AAA0BC413DF75BA328087915DF8A500C19D3E95016A5E62A89`)
and Runtime (`B180428C0AE2B889B732F0B9A08B90C01E53C734E6E2B23D85262FF6DE02FBCB`).
The isolated guest lacked a Steam IPC connection. The measured transport was
IP direct. The desktop clipboard and a physical keyboard were outside this run.

The full build passed. Initial solution checks passed 8,162 of 8,163 functional
tests and 917 of 920 gates. The catalogue, wire baseline and type-name issues
were fixed. All 99 affected functional checks and 43 gates then passed. The
solution-wide format check passed after removing an unused import. The unit
test moves a pointer between reads and verifies that Tab captures the current
cell. The optional per-frame allocation study was outside this change.
