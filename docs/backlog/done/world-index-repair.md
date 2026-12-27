# World list repair

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/cross-cutting/saves-and-recovery.md`](../../design/cross-cutting/saves-and-recovery.md)

## Observations on `97b841330`

One client issued 897 missing-folder warnings for distinct stale index entries at startup. These are cache references. No loss of saved worlds can be inferred from this observation.

## Player outcome

Opening the list shows every world present under the selected save
root. A missing folder cannot hide a real one. A guest inspecting
the list leaves the cache alone. The owner receives one useful
diagnostic for missing folders. A repeat visit to an unchanged list
does no repair work. Neither path changes a world or its backups.

## Run sheet

- [x] Check the source of stale entries and the cost of a large repair using a synthetic root. Protect all live worlds, backups and read-only callers.
- [x] Verify actionable diagnostics, correct listing and a quiet second read after repair. Do not modify a player’s files.

## Result

The log contained 897 distinct cached IDs dated October 5 through
December 12. The warnings fell within 17 ms. The owning delete path
removes its row, but a folder moved outside the repository or an
interrupted cache update can leave unmatched rows. The logs do not
identify who moved any specific folder.

The old comparison searched the entire folder list for each row
and rescanned disk for a rebuild. A writable listing now reuses
one sorted scan, compares complete rows and counts missing references
in one pass with a set. The warning gives the missing and live
counts and directs the reader to check the selected save root.
An absent cache on a fresh root is normal. Invalid rows, duplicate
rows and changed metadata also trigger a rebuild.

Run `WorldRepositoryIndexTests` with detailed console output on
the isolated test root. The same 129 live folders and 897 missing
references produced 897 warnings before and one after. Single
samples with a recording logger took 16.39 and 8.11 ms respectively.
The read-only call kept the stale cache byte for byte. The repaired
list matched disk, retained the last-opened pointer and left the
file set, snapshot, metadata and backup bytes unchanged. The next
read emitted no logs or writes. The duplicate-row and null-row
regressions also failed before the change and passed afterward.
The solution built cleanly and all 506 focused tests passed.
No player directory was opened for repair.
