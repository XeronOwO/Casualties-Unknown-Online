# Trap-layout snapshot has no in-session recovery

- Status: Done
  **Accepted 2026-10-12 in batch `20261012-c`**: every row passes — six cases pass and the prefab-skip row is read from the committed adapter branch.
- Priority: Medium
- Category: Network / sync coverage / world entities
- Source: Sync coverage audit 2026-09-09 (`docs/evidence/sync-coverage-matrix.md` row W6, after the independent adversarial review reclassified it from OK)
- Related: `done/runtime-entity-spawn-backfill.md`, `done/sync-cadence-review.md`, `done/trap-layout-entry-snapshot-staleness.md`

## Problem (evidence)

`TrapLayoutSnapshot` (NetMsg 79) is the host's authoritative generated trap/mechanism
layout. It is sent only on a world-entry edge:

- Only send call site: `src/CasualtiesUnknownOnline.Runtime/Session/World/WorldEntryFanout.cs:39`
  (inside the ordered group), via
  `src/CasualtiesUnknownOnline.Runtime/Session/World/EntityEventChannel.cs:341`
  (`public void SendTrapLayoutSnapshot(ulong targetSteamId) => _trapLayout.SendSnapshot(targetSteamId);`)
  → `src/CasualtiesUnknownOnline.Runtime/Session/World/TrapLayoutRegistry.cs:55`.
- The 60 s host cycle does **not** include it: `src/CasualtiesUnknownOnline.GameAdapter/World/WorldEventSync.cs:129-135`
  re-sends block state, block damage, the kernel checkpoint and keypad codes only.
- The kernel checkpoint does not carry the layout (no `TrapLayout` type exists anywhere in
  `src/CasualtiesUnknownOnline.GameState`), so the kernel fallback cannot heal it either.
- Recovery is therefore edge-driven: world entry, layer regeneration, reconnect or
  death → re-entry. While a member stays continuously in the world there is no in-session
  repair, and the apply is partial by design (an entry whose prefab name does not load is
  skipped with a trace).

## Goal

A swallowed trap-layout snapshot converges while the member stays in the world, and the
layout stays host-authoritative (materialize missing, destroy surplus — never resurrect an
entity the world has since removed).

## Design direction (decide at implementation)

1. **Piggyback on the existing 60 s cycle** — add `SendTrapLayoutSnapshot` to the same
   in-world member loop as the block-state resend (small, absolute, idempotent).
2. **On-demand repair** — the guest reports a layout hash / missing-entry request and the host
   answers with the snapshot.
3. **Accepted loss** — rejected: a missing or surplus trap changes gameplay (trigger, damage,
   consumption).

## Acceptance matrix

| # | Scenario | Expected |
|---|---|---|
| 1 | Host layout differs; the world-entry snapshot is dropped | Guest converges without an InWorld edge |
| 2 | Late joiner | Layout applied exactly once |
| 3 | Reconnect while in world | Same; no duplicates |
| 4 | Layer regeneration | New layout replaces the old one; no stale entries |
| 5 | Entity destroyed after the snapshot | Not resurrected |
| 6 | Prefab name fails to load | Skipped with a trace (existing partial-apply semantics preserved) |
| 7 | Third-party guest | All peers converge to the same layout |

## Non-goals

- Changing the deterministic generation or the physics-query divergence that makes the
  snapshot necessary.
- Runtime-created non-trap entities (`done/runtime-entity-spawn-backfill.md`).

## Landing record (2026-09-18)

**What landed.** The snapshot now has an in-session repair path, and the table it sends is
re-derived from the live host scene first:

- `WorldEntryFanout.SendInSessionRepair(steamId)` owns the periodic in-world repair set
  (block state, block damage, trap layout, kernel checkpoint, runtime-entity snapshot).
  `WorldEventSync`'s 60 s host block calls it once per in-world member, so the layout no
  longer depends on a world-entry edge. The Runtime seam is where a future absolute
  in-world table has to be added: the trap layout was missed for exactly as long as the
  entry group and the cycle's subset were owned in two different places.
- The repair re-derives the table from the LIVE scene before sending: the host scan
  (`TrapLayoutScanner.RefreshLayout` when this landed — SUPERSEDED 2026-09-19 by
  `done/trap-layout-entry-snapshot-staleness.md`: the re-derive now belongs to the send path
  itself, through the `ILiveTrapLayoutSource` port, and that method is gone) →
  `IWorldControl.ReplaceTrapLayout` → `TrapLayoutRegistry.Replace`. A generation-time record
  can therefore no longer resurrect a trap the world has since removed (a self-destructed
  turret, a broken crystal).
- `TrapLayoutRegistry.Replace` refuses an EMPTY scan against a non-empty table and reports
  that in its return value, which the scanner logs as a WARNING: inactive and unloaded
  objects are invisible to the scene scan, so the fail-safe direction is a stale entry —
  cleared at the next generation edge, which is also the only escape when a layer genuinely
  emptied — rather than a mass destroy on every guest. The refusing branch is observable in
  the field instead of silent.
- The dead `IKernelProtocolControl` dependency was deleted from `WorldEventSync`,
  `GameAdapterDomains` and `GameAdapter` — its only use was the checkpoint send that moved
  into the repair set.

**Tests.** `TrapLayoutSimulationTests` (11 cases, 6 new): the repair delivers the layout with
no world-entry edge (`InSessionRepair_DeliversTheLayout_WithoutAWorldEntryEdge`); the entry
edge alone delivers nothing, so the repair is load-bearing
(`WithoutTheRepairCall_TheEntryEdgeAloneNeverDeliversTheLayout`); the repair carries every
absolute table the cycle owned, including a checkpoint the GUEST really restores
(`InSessionRepair_CarriesEveryAbsoluteTableTheCycleOwned`, subscribing
`ItemKernelAuthority.CheckpointRestored`); `Replace` drops a removed entry and returns true
(`ReplaceLayout_DropsTheRemovedEntity_SoTheRepairCannotResurrectIt`); the empty-scan fail-safe
REFUSES the replace (`Assert.False`) and the kept entry still rides with its identity
(`ReplaceLayout_EmptyScanAgainstANonEmptyTable_KeepsTheTable`); an empty layout sends nothing
(`InSessionRepair_EmptyLayout_SendsNothing`).

**Verified / not verified.** Machine-checked: the Runtime repair seam, the registry
replace semantics and the wire delivery to a member. NOT exercisable in the test host:
`WorldEventSync.Update` and the adapter's live-scene scan (a `TrapLayoutScanner` method when
this landed; `LiveTrapLayoutSource` since 2026-09-19) are Unity-typed
(`Time.unscaledTime`, `FindObjectsOfType`, `HarmonyTraverse.IsGenerating`), so the adapter
wiring is code-reviewed and belongs to the unified dual-client acceptance pass.

**Residuals.** (1) CLOSED 2026-09-19 by the successor ticket
`done/trap-layout-entry-snapshot-staleness.md`: the world-entry fanout sent the table as last
derived, so a member entering between two repairs could materialize an entity the host had
since removed (transient — the next repair made the guest destroy the surplus). The re-derive
now happens inside BOTH group sends, through the `ILiveTrapLayoutSource` port, and is skipped
while a layer is generating exactly as before. (2) The repair sends the full table per
in-world member per minute; the snapshot is small and absolute, and the first-resend
latency question is decided in `done/sync-cadence-review.md` (landed: a still-open entry window is answered with the in-session repair set).

**Review.** The independent adversarial pass ran on the frozen code and reproduced both
commands (10/10 focused at the time, gates green after the evidence re-point). Its findings,
fixed in the same commit: the empty-scan refusal was silent (now `Replace` returns false and the
scanner logs a warning), two of the new cases pinned counts rather than identity (now full
kind/position/prefab assertions), the kernel leg asserted only that an envelope arrived (now a
real checkpoint restore on the guest), and the scene re-derivation now runs only when at least
one member is in world, so the refusal warning cannot be drowned by menu-time scans.

**Evidence.** `docs/evidence/sync-coverage-matrix.md` row W6 → `OK` (48 OK / 7 event-only
/ 0 fallback-only / 9 transient); the gap-list entry is closed with this ticket; the
inline anchors that quoted the moved sends were re-pointed to the new owner
(`WorldEntryFanout.SendInSessionRepair`) and three W6 anchors were added (824 entries).

## Verification by build

- **2026-10-12, offline check on `3bacc6fc`**. Checks included `TrapLayoutSimulationTests`, `TrapLayoutMaterializationTests`, `ReconnectWorldSnapshotTests`, `TrapLayoutAlignTests`, `TrapLayoutEntryFreshnessTests`. Cases — 7 passed.
