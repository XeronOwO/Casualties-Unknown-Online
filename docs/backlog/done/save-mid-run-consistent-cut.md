# S3 — Mid-run consistent cut and world diff

- Status: Done (2026-09-17) — S3.1–S3.5 landed, the mid-run cut and its replay are in the product, and the rows that judge
  them are green in the acceptance batch.
- Priority: High

## What it was

A save taken in the middle of a run had to cut the run at one frame-end seam instead of mid-frame: the world diff captured
at that seam, the host's own characters written back through the same seam, and the Continue replaying the rows in an order
the live world can absorb. Anything that cannot be cut consistently (transients such as open minigames) is dropped by a
per-row policy table, and the restore report names every row the archive carried that the live world did not take.

## Where it landed

- Cut writer split out of `WorldSaveService`; the frame-end pump seam carries the armed cut (`/save` on the host console,
  the menu return upgraded to a mid-run cut at the same seam).
- World-diff capture and replay live in the Runtime, so their order and caps are testable; the archive's game-table rows are
  the only ones written back into the game's own list, and a refused handover keeps both halves pending until a layer
  boundary cancels it.
- Native run fields (rarity multipliers, the run clock base, the recipe unlock table) ride the kernel run baseline and
  `run.json`'s `native-run-fields` row; native character fields (`lastHappiness`, `caloriesConsumed`, `WoundView.cInfo`)
  ride `CharacterDataMsg.NativeFields` and are written back by the restore path's second pass (decision 170, 171).
- A snapshot that carries none of the native fields is named as damage in the restore report rather than dropped.

## Ways to check it

`WorldSnapshotCodecTests.Encode_Twice_ProducesTheSameBytesPerPath` (two encodes of one checkpoint are byte-identical, so no
clock or counter leaks into the domain tables), `WorldSaveCutSeamTests` (the resolved window, the deadline and the re-arm),
and the acceptance rows that cut a world with open lockables and read it back.

## Verification

The per-increment detail this ticket used to carry (scope by scope, cycle by cycle) is in its Git history (`git log --follow -p`).
scope, cycle by cycle) is in its git history (`git log --follow -p`).

## Verification by build

- **2026-10-01, build `2efca14b8`**. Repeat with `container-fill`. Cases — 6 passed, 1 unverified.
  - Passed — Mined/placed/quaked blocks + partial damage. Before the cut: ground `rosepod#host-item-267` World, `duffelbag#host-item-314`/`burger#host-item-315`/`scrapmetal#host-item-316` Carried. The cut's own files carry them (`characters/…json` 3 items, `items.json` World/Carried rows, verified against `live/` before the continue).
  - Unverified — Buildings/traps/fluids/enemies. Run E2 staged all four in a live session and restored that cut: the cut carried `80 enemy row(s)` (79 live + 1 tombstone), `235 fluid chunk(s)`, `24 world-entity row(s)` = `building-health 20` + `trap-consumption 2` + `trap-state 2`, `330 item row(s)`, `1786 world-block row(s)`, 2 characters.
  - Passed — In-flight states. Two in-session cut/continue cycles plus a fresh-process entry: every cycle restored the staged ids and the character restore applied 3 items (`d2-*-restore*`).
  - Passed — Mid-frame cut consistency. Sibling; this batch's solo restores returned to layer 0 with the same layout reads.
- **2026-10-01, build `e86241a5`**. Repeat with `item-drop`. Cases — 2 passed, 5 unverified.
  - Unverified — World items (ground/container/hand). Carried + container halves pass: the bag and its two children keep identities/locations across restores; the ground resting was not driven (`item-drop`/`spawn` not exercised) and the worn resting is the ticket's named gap.
  - Unverified — Buildings/traps/fluids/enemies. Buildings/traps half pass: the archive carries 3 `building-health` rows (two at health 0) and 4 `trap-consumption` + 4 `trap-state` rows, the restore applied all 12 world-entity rows, and the consumed trap's position is empty after the restore; fluids and enemies were not staged (no `floodfill`, `CrystalEnemy=0`), opened lockables are the named gap.
  - Unverified — In-flight states. The run never took a cut across a deferred window: no lethal hit was applied before a `/save`, so the deferral/count report was not observed live.
  - Unverified — Save → load → save → load. Three cut/continue cycles ran and the reads stayed stable (same item ids, same cells), but the fingerprint half needs a second fingerprint and this run has only the world-entry pair — see the sibling fingerprint.
  - Unverified — Mid-frame cut consistency. The manifest/payload revision equality is visible (cut `revision 1597`, decoder `revision 1597`); the "cut across a container operation" half was not staged.
- **2026-11-07, build `7f3c5cfe`**. Complete native lockpicking, take a mid-run cut and continue. The unlock sound and zero health marked the initial opening. The next cut retained the opened container facts.
- **2026-11-08, build `99ed67d6`**. After a mid-run restore one block retained damage 20 and a second remained absent. The worn pack stayed equipped and the nested food had exactly one parent.
- **2026-11-08, build `9869d734`**. After Continue the host had the four restored carried items. Rejoining members entered with fresh items. The test distinguished the living character's inventory from the corpse.
- **2026-11-08, build revision unrecorded**. The explosion and save attempts bracketed the pending interval but missed it. One cut committed at revision 2235 after the drop flush. The live attempts did not prove rejection while a drop was pending.
