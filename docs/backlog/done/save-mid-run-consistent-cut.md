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

## Evidence

`docs/evidence/acceptance/save-mid-run-consistent-cut-20261001.md`,
`docs/evidence/acceptance/save-mid-run-consistent-cut-20261001-q.md`,
`docs/evidence/acceptance/save-mid-run-rows-3-5-20261108-n.md`,
`docs/evidence/acceptance/save-mid-run-consistent-cut-20261108-n.md`,
`docs/evidence/acceptance/save-mid-run-open-lockables-20261107-v.md`,
`docs/evidence/acceptance/save-mid-run-corpse-20261108-r.md`. The per-increment detail this ticket used to carry (scope by
scope, cycle by cycle) is in its git history (`git log --follow -p`).
