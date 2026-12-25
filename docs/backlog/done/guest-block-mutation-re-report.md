# Guest world-block mutations have no periodic re-report

**State note (2026-09-11):** this is the W1 landing record. Since it was written, CUO's own
partial-damage registry was DELETED (`done/block-damage-table-capacity-alignment.md`): the
authoritative partial-damage table is now the GAME's own `WorldGeneration.world.blockDamages` list,
read at snapshot time. References to `BlockDamageRegistry.cs` below are historical.

- Status: Done (batch `20261002-o` — every row of the acceptance matrix passes: rows 1–4, 6, 8, 9 and 10 in this batch, row 5 in batch `20261002-k`, row 7 in batch `20261001-y`)
- Priority: High
- Category: Network / sync coverage / world blocks
- Scope (2026-09-07): Check whether world block changes can recover periodically if an event goes missing. See rows W1 and W2 of the [sync coverage audit](../../evidence/sync-coverage-matrix.md) dated 2026-09-09.
- Related: `done/block-break-first-writer-wins.md`, `done/trap-destruction-drop-quantity-desync.md`, `done/sync-cadence-review.md`

## Problem (evidence)

Host → guest converges; guest → host does not.

- The host owns the block difference table and the 60 s absolute resend:
  `src/CasualtiesUnknownOnline.Runtime/Session/World/WorldStateMessageService.cs:35`
  (`private readonly Dictionary<(int, int), ushort> _damagedBlocks = [];`),
  `:299` (`public void SendBlockStateSnapshot(ulong targetSteamId)`),
  driven by `src/CasualtiesUnknownOnline.GameAdapter/World/WorldEventSync.cs:122`
  (`if (IsHostMode && _session.SessionActive && Time.unscaledTime - _lastSnapshotResend > 60f)`).
- The guest reports a local mutation only at the `SetBlock` trigger and keeps no
  difference table:
  `src/CasualtiesUnknownOnline.GameAdapter/World/WorldEventSync.cs:214`
  (`_world.SendBlockPlacedReport(pos.x, pos.y, block);`),
  `:173` (`// world and applies the table). Guests do not track — they only apply.`).
- The guest's report path is a single send with no retry:
  `src/CasualtiesUnknownOnline.Runtime/Session/World/WorldStateMessageService.cs:202`
  (`_sender.Send(_session.HostSteamId, NetMsg.BlockPlaced,`).
- A swallowed guest report therefore never enters the host table; the 60 s
  snapshot omits that cell and cannot heal it. The divergence persists until a
  reconnect regenerates the guest world (losing the local mutation and its drops)
  or a later host write lands on that cell.
- Partial block damage (row W2) shares the same asymmetry: the registry is
  host-only (`src/CasualtiesUnknownOnline.Runtime/Session/World/BlockDamageRegistry.cs:32`,
  `if (_session.Role != SessionRole.Host)`), so a swallowed guest damage report is
  not re-reported either; only the terminal break state (this ticket) can heal it.
- The 60 s host resend is not the only exposure: the documented lazy-Steam-P2P
  swallow window is up to ~30 s after world entry
  (`src/CasualtiesUnknownOnline.GameAdapter/World/WorldEventSync.cs:106`).

## Goal

A guest block mutation (place / break / air write) whose report is swallowed
converges to the host's authoritative result without a reconnect, and the host's
absolute snapshot then heals every peer. First-writer-wins semantics stay intact.

## Design direction (decide at implementation)

1. **Guest diff re-report (symmetric to the host)** — the guest keeps a local
   deviation table against its generated baseline and re-reports it absolutely
   (same cadence family as the host, e.g. 60 s) and on member (re)entry. The host
   applies the existing arbitration (`WorldEventSync.OnRemoteBlockPlaced`), so
   first-writer-wins is unchanged.
2. **Host request/repair** — the host asks each in-world guest for its deviation
   table periodically; the guest answers with the absolute set.
3. **Accepted loss** — rejected: this is the user-visible divergence the audit
   was asked to resolve.

Option 1 mirrors the existing host mechanism and should not need a new wire
message (reuse the `BlockPlaced` / `BlockDamaged` family). The re-report must be
idempotent and must never resurrect a cell the host has since overwritten.

## Acceptance matrix

| # | Scenario | Expected |
|---|---|---|
| 1 | Guest mines a block; its report is dropped by the fake network | Host converges to the guest's cell without reconnect; guest keeps its result |
| 2 | Guest places a block; report dropped | Same |
| 3 | Guest air write (earthquake / environment break); report dropped | Same, including the drop arbitration |
| 4 | Host writes the same cell after the guest's swallowed report | First-writer-wins result preserved; no ping-pong |
| 5 | Third-party guest view | Every peer converges to the same cell |
| 6 | Guest reconnect | Host table and guest world agree; mined blocks are not resurrected |
| 7 | Layer regeneration | Table resets with the new baseline; no stale re-report |
| 8 | Table cap (`MaxDamagedBlocks` = 65536) | Re-report respects the cap; overflow is logged, never silent |
| 9 | Solo → lobby → guest joins | The accumulated diff is handed over exactly once |
| 10 | Partial damage then break, both reports dropped | The terminal state converges; the crack state is healed with it |

## Non-goals

- Anti-cheat / strict validation of guest block reports.
- New wire message ids unless the implementation proves one is required.
- Host-side cadence tuning (landed in `done/sync-cadence-review.md`: the entry group's first resend is now the repeat-answer repair, and the first resend after a world entry follows the guest's own 5 s window).

## Landed (2026-09-09)

**Mechanism (design option 1, adapted).** The recovery unit is the guest's
*unacknowledged report*, not a deviation-vs-baseline table: the guest keeps
`PendingBlockReportTable` (cell → block, cap 65 536, upsert on a newer local
write), populated by `SendBlockPlacedReport` **before** the send.
`BlockReportFallback` (armed by the first outstanding entry) re-reports every
entry on the shared fallback cadence through the new `WorldReportFallbackPump`; a swallowed
report is re-sent until the host answers. An entry is dropped the moment the
host's answer for that cell arrives (the accepted relay echo or the targeted
correction); the whole table is cleared when a new world/layer baseline is
applied (`WorldParamsService.Apply` → `ResetPendingBlockReports`, symmetric to
the host's `ResetDamagedBlocks` at its generation boundary).

**Host side.** The host now answers every report:
- accepted → the relay includes the reporter (same-value `SetBlock` is a no-op;
  the echo is the acknowledgement) and every other member;
- refused (first-writer-wins) → a targeted `SendBlockPlacedCorrection` with the
  host's current cell, so the reporter converges instead of staying diverged
  forever when the host's cell is at the generated baseline (the old silent
  refusal had no heal path at all);
- a remote `BlockDamaged` that breaks the host's block records the air
  transition in the host's difference table and relays it
  (`OnRemoteDamageBrokeBlock`): the `SetBlock(0)` inside `DamageBlock` runs under
  `RemoteApply`, so the local-report hook stays silent and the host's absolute
  snapshot would otherwise omit the cell forever.

**Independent adversarial review (fresh context) → two MAJOR findings fixed.**

1. The world-entry snapshot apply (`OnRemoteBlockState`) did **not** run under
   `CallContext.RemoteApply`, so every snapshot cell fired the SetBlock postfix
   and was echoed back to the host as a guest mutation — the host's own state
   re-reported, and now amplified into a correction per cell per snapshot. The
   apply loop is wrapped in `RemoteApply`, and the air-write bookkeeping is
   skipped for unchanged cells (a reporter's own echo can no longer suppress its
   local building-drop roll).
2. The `WorldSnapshotComplete` marker was the wrong reset boundary: it fires on
   every world-entry/reconnect, so a reconnect-while-in-world would silently
   drop the guest's unanswered (and still locally applied) mutations, while a
   layer regeneration was only covered once the marker arrived. The reset moved
   to the guest's world/layer apply boundary; the marker deliberately does not
   clear.

Minor findings were also fixed: the overflow-log episode flag resets, the
break-path relay includes the reporter (its echo clears the pending entry), the
cadence doc states the real arming semantics, the fallback re-arms on a
backwards `Environment.TickCount` instead of stalling, and the
`BlockPlacedMsg`/`BlockPlacedHandler` comments match the new answer semantics.

**Known limitations (recorded, not hidden).**

- Two local writes to the SAME cell inside one round trip: the first answer
  clears the cell's pending entry, so a swallowed second report falls back to
  the host's 60 s snapshot (the host's authority wins; bounded and
  self-healing). Fixing it needs per-report sequencing on the wire.
- The adapter's arbitration shell (the host answer branch, the break-path
  recording, the snapshot `RemoteApply` wrap) is not exercisable in the test
  host — it needs the live Unity world. Those branches rest on code review plus
  the unified dual-client acceptance pass.

**Evidence.** `docs/evidence/sync-coverage-matrix.md` row W1 → `OK` (the matrix stands at
49 OK / 6 event-only / 0 fallback-only / 9 transient today — the numbers this record was
written with, 46/9/0/9 and 750 entries, were the state at landing and moved on with the W6
and W2 cycles; 835 entries now), inline anchors re-anchored and
extended, W2 split into
`done/guest-partial-block-damage-re-report.md` (landed 2026-09-18), the break-drop loss
recorded in `done/guest-break-drops-recovery.md`.

**Verification.**

- Red (recorded in-session): the integration tests failed on the unfixed code —
  `Assert.Single() Failure: The collection was empty` (the report was never
  recorded); after the recording-only step they failed with
  `The collection contained 2 items` (the entry was never cleared). To
  re-observe: comment out `RecordPendingBlockReport(x, y, block);` in
  `SendBlockPlacedReport` (first red), then restore it and remove the `Remove`
  call in `OnBlockPlacedReceived` (second red).
- Green: `GuestBlockReportRecoveryTests` (6) + `PendingBlockReportTableTests`
  (5); full suite 2 612 + 32 gates (2 644) pass after the review fixes;
  `dotnet format` clean; build 0 warnings / 0 errors.
- Deployment (re-verified after the review fixes): the latest build is deployed
  to the machine game dir and every deployed CUO assembly hash equals its build
  output — `CasualtiesUnknownOnline.Runtime.dll` `2D33960C…`, `GameAdapter`
  `7A7C36B4…`, `GameState` `E7AD7F07…`, `Protocol` `B8D3E100…`, `Abstractions`
  `9B46422D…`, `CasualtiesUnknownOnline.dll` `F9A650A8…`.

### Acceptance matrix coverage

| # | Covered by |
|---|---|
| 1 | `SwallowedGuestReport_IsReReportedOnTheFallbackCycleAndConverges` (air write onto a solid host block; the host adopts it, relays, the reporter's echo clears the entry) |
| 2 | the same report/arbitration shape (the host answer is value-agnostic); no separate placement test — the placement branch is the same code path |
| 3 | the same test: the air write IS the recovery entry; the drops arbitration is NOT covered here (its own ticket `done/guest-break-drops-recovery.md`) |
| 4 | `RefusedReport_IsAnsweredWithTheHostsAuthoritativeValue` (first-writer-wins: the host's cell stands, the reporter converges, no ping-pong) |
| 5 | the same test asserts `w.ReceivedCount(w.G2, NetMsg.BlockPlaced) >= 1` — the accepted relay reaches the third member |
| 6 | `WorldSnapshotComplete_DoesNotDropUnansweredReports` (a reconnect keeps the pending report; the marker is not a world boundary) |
| 7 | `ResetPendingBlockReports_ClearsThePreviousWorldsReports` (the layer/world apply boundary clears); the adapter wiring (`WorldParamsService.Apply`) is code-reviewed only |
| 8 | `PendingBlockReportTableTests.Report_AtCap_RefusesNewCellsButStillUpdatesExisting` + the once-per-episode warning in `RecordPendingBlockReport`; `DefaultCap_MatchesTheHostDeviationTableBound` pins both tables to one bound |
| 9 | the world-entry fan-out (existing `WorldEntrySnapshotTests`); the guest table starts empty per world and the apply-boundary reset is tested |
| 10 | the break's air write is the re-reported entry and the host's applied air write clears the crack via `OnBlockAirWrite` (adapter-side, dual-client acceptance) |

## Acceptance attempt 2026-10-02 — batch `20261002-o`

Record: [the recorded checks](#verification-by-build).

The three-client run armed the inbound blackout on the host for a few seconds per scenario, so the
guest's report of each marker write was genuinely swallowed while the sessions stayed alive — the
capability batch `20261002-k` lacked. Rows 1, 2, 3 and 4 pass with three-end cell convergence after the
fallback re-reported (the host log carries the swallowed break's `[BlockBreak]` line and the guest log
its `[BlockSync] re-reported N unacknowledged block mutation(s)`), and row 8 passes through the
product's own bookkeeping type on an isolated instance (`filled=atCap=65536`, `refused=true`,
`latch=true`, the once-per-episode warning in the real log) because a live fill would arm the pump.

The batch ran in two sessions the same evening. The first staged rows 1–4 and 8 (see above). The second
staged rows 6 and 10:

- **Row 6 — in-place re-entry: pass.** One cell was marked by the host (`512,1004`) and one by the guest
  (`511,1004`), both air on all three clients before the re-entry. The guest then ran `leave-world` →
  `home.leave` (lobby 0) → `join-lobby` the same id; the host log shows `Handshake … ignored: not a
  lobby member` → `Peer … reconnected — presence reused` → `Handshake confirmed end-to-end`, and its
  `World join sent to 1 member(s) (… baseline follows: True)` fan-out delivered the snapshot. Both
  marked cells read `0` on host, guest and the third client afterwards, and a full 11 × 6 grid
  comparison is identical on all three — nothing was resurrected. Read immediately after `join-lobby`
  returned, the guest still showed its own generated block on both cells (`host=0 / guest=2 / alt=0`):
  a re-entry verdict must be read after the snapshot applies, not on the join call's own answer.
- **Row 10 — partial damage then break, both swallowed: pass.** Read immediately after the crack (host
  still armed), the guest's own counters reported `damage=1` while the host and the third client still
  held the undamaged cell; between the two windows the host adopted the re-reported crack
  (`block=8, damage=40`). The break then went out inside a second window, the guest's counters showed
  `block=1`, and after the fallback all three clients read the cell as air with every counter back to
  `0/0/0`. The first session's `unproven` came from reading the counter only after the follow-up break
  had cleared the damage row — a read-order error, corrected here.

Remaining: nothing — row 9's third session completed the matrix. The host played solo first (a run
started with no lobby) and broke `(514,512)`, then created the lobby from inside the world; the guest
joined and the host's own `Continue` restored the same world from its live snapshot. The member's entry
is the one that carried the baseline: the host log has `Sending world-entry snapshot group to
<third-client>.` exactly once, both members adopted the host's generation baseline
(`Generation stream reset to captured baseline (16 bytes: 5BC63874ED935DFC798E76021AB1F8E4)`), and the
solo-marked cell reads `0` on host, guest and the third client. The exactly-once denominator is the send
side (the entry-group send count); a per-member apply counter is named in the record as the instrument a
stricter review would want.

The runbook and the batch's three recipes (`block-read-at`, `block-set-at`, `block-break-at`) stay with
the batch record.

## Verification by build

- **2026-10-01, build `725fe0f4d`**.
  - Unverified — Guest reconnect: the host's table and the guest's world agree; mined blocks are not resurrected. The guest's lobby rejoin did NOT re-activate its session (`role:Guest, active:false, inWorld:false`. The same for the third client), and a clean relaunch that rejoined the same lobby stayed inactive as well: the recorded this-machine rejoin wedge reproduced.
  - Unverified — Layer regeneration: the table resets with the new baseline; no stale re-report. Not driven in this session — no `skiplayer` descent was run before the run closed.
  - Unverified — Solo → lobby → guest joins: the accumulated difference is handed over exactly once. The host was solo in the world while both guests sat in the lobby, and after the host's re-entry the mined cells arrived as air on both guests (same artifacts as row 6): the difference was delivered, but "exactly once" was not instrumented and the delivery path was the host's re-entry fan-out, not the row's own lobby-join edge. The scenarios need a dropped report (or a 65 536-entry fill): this machine has no message-swallow injection (batch scope, capability boundary). Named open.
- **2026-10-01, build `4b28a64dd`**. Repeat with `game-console`. Immediately before the descent all three clients held the same 128 damaged rows. Swallowed-report family and an unreachable table fill (the batch scope's capability boundary, unchanged).
- **2026-10-02, build `f6aa2162d`**. Repeat with `block-read`, `block-hit`, `net-receive-blackout`, `block-report-pending-count`, `block-read-at`. Cases — 8 passed. Guest broke `(512,967)` `8 → 0` inside the window, guest pending `block` stayed `≥1` after disarm, then `0` with the guest log's `[BlockSync] re-reported 2 unacknowledged block mutation(s) to the host.`; host log `[BlockBreak] …remote damage broke the block at (512,967) without an air-write report…` and all three clients read `(512,967)=0`. Guest wrote `(510,968)` `0 → 2` inside the window, guest pending `block` held `2`; on re-read host, guest and the third client all read `2` — the swallowed placement converged; a later host quake removed the cell. Host wrote `(510,966)=3` first (guest applied the relay); the guest's `=2` write inside the window diverged it to `2` while the host stayed `3`; when the fallback re-reported, the host's value stood and the guest converged to `3` — host `3/3/3`, guest `3`, third client `3`, pending drained to `0`, no oscillation in repeated reads. The isolated `GuestBlockReportBookkeeping` instance reached the product's own cap: `filled=65536, atCap=65536, refused=true, latch=true, updateExisting=true, cleared=0, latchAfterReset=false`, and the client's real log carries the full-table warning and the reset account line; the evidence is the isolated instance, not the live table. The host started a run with no lobby (solo) and broke `(514,512)` (`1 → 0`). It then created the lobby from inside the world and the guest joined.
