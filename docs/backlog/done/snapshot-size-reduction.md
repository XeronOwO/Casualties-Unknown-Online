# Snapshot size reduction

- Status: Done
- Acceptance on 2026-10-01: the string table, the direct-string fallback and the version bumps hold; the run's probe reproduced 25,732 -> 23,939 bytes for the 600-item checkpoint.
- Priority: Low
- Category: Networking observability / optimization
- Source: original backlog — Open work

## What landed

Checkpoint snapshots now use a checkpoint-local item-definition string table.
The dominant measured family in a correctness snapshot is the repeated game
item definition id on every item; instead of encoding the same string once per
item, `WireCheckpoint.ItemDefinitionTable` carries the unique ids once (chunk 0)
and each `WireItemIdentity` carries a 1-based index.

- `WireItemIdentity.DefinitionIndex` (0 = direct-string fallback) added.
- `WireCheckpoint.ItemDefinitionTable` added (chunk 0 only).
- `WireCheckpointAssembler.Split` builds the unique table and writes compact
  indexed identities (when a definition id repeats; all-unique checkpoints keep
  the direct-string form); `Assemble` expands them before restoring.
- No change to item kernel model, command/event wire, state-stream payloads,
  chunk batching, or reliability semantics. `ProtocolVersion.Current` bumped
  4 → 5 and `CheckpointSchemaVersion` bumped 1 → 2 for the wire checkpoint
  shape change; the existing handshake rejects mixed-version sessions before
  any checkpoint is exchanged.
- Regression: repeated 600-item checkpoint encoded size drops from 25,732 bytes
  to 23,939 bytes (-1,793 bytes, ~7%); the size-budget test was red before the
  implementation and green after.

Selfcheck:
`docs/evidence/selfchecks/protocol/checkpoint-string-table-selfcheck.md`.

Verification: `dotnet build` clean, `dotnet format` clean, 2256 tests green,
architecture/event-replay/entity-event/delivery gates pass.

## Non-goals

- No delta encoding or per-field compression yet; this is the second
  measurement-driven, clearly-safe checkpoint reduction after the traffic
  baseline landed.
- No changes to the high-frequency state stream; if a future measurement shows
  that family dominates, a separate reduction ticket stays appropriate.

## Verification by build

- **2026-10-01, offline check on `15ffc42a`**. Encode the same 600 repeated definitions with direct strings and with the table. The readings were 25,732 and 23,939 bytes against a 24,000-byte budget. All nine `KernelWireMapperTests` and four `NetworkTrafficBaselineTests` passed, including the unique-ID control and the malformed-index rejection.
