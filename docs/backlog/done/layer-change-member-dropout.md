# Consecutive layer changes drop the members out of the world and storm the log

- Status: Done (batch `20261007-c`, 2026-10-07: the row re-driven with BOTH members' inbound parked inside
  ONE command PASSES — both members stay in the world with the item they carried across the change, and
  every client's growth read as a size stays at 0.35–0.6 MB/min against the ~8.2 MB/min storm. The same
  session's unparked control still drops both members and returns them inside 30 s, so the park is the
  deciding variable. History: batch `20261007-a` rejected this row on the shape it could only half protect
  and filed the family's third producer, which is bounded and read in
  `done/remote-clone-warning-storm-on-member-dropout.md`. The member-recovery half stays split out in
  `todo/layer-change-member-recovery.md`.)
- Priority: Medium
- Category: World generation / layer transition / observability
- Source: agent acceptance batch `20261005-b` (2026-10-05), observed while staging that run's row 4 and
  recorded there as a limit; promoted to development work by the user's 2026-10-06 ruling that "not
  introduced by this change" is never a reason to leave a defect alone.
- Related: `done/layer-mod-baseline-divergence-on-continue.md` (the same warning from another producer),
  `todo/layer-change-member-recovery.md` (the split-out recovery half),
  `done/remote-clone-warning-storm-on-member-dropout.md` (the third producer of this family, filed by the
  2026-10-07 batch), `done/guest-generation-segments-over-host-absence.md`,
  `done/reenter-baseline-adoption.md`,
  `done/steam-transport-send-limit-runaway.md` (the sibling unbounded-warning family),
  [recorded checks](#verification-by-build) (the rejection's own record)

## Symptom (evidence)

Batch `20261005-b` needed a layer change to empty the host's world-item table (that row's shape). Its own
record (`docs/backlog/done/guest-command-loss-reconciliation.md`) states that after the
first staging attempt's layer change the two members were out of the world with a repeating
`[LayerMod] baseline divergence` warning storm: the guest's rolling log grew from 0.8 MB to 33.4 MB in
about four minutes. Nothing recovered on its own — the batch restarted all three clients cold and judged
the remaining rows in a second session.

The same record's limits name the two facts that make this a mechanism rather than a one-off:

1. Each staging attempt costs a layer change, and **a second layer advance follows the first on its own
   about 9 s later** — so one command is already a consecutive change.
2. At +4.1 s after the first attempt's change the member had no local body at all
   (`container-read mode=local` → `no-local-body`), which is why its destroy probe found nothing to
   destroy.

The run's third attempt (`r4d-*`: one change with both ends' inbound parked for 9.7 s) succeeded, so the
hazard did not block that row, though it cost the batch a session.

## Ownership (checked 2026-10-06)

| Fact | Origin |
|---|---|
| The warning and the decision it reports | `LayerModifierSync` (the `[LayerMod] baseline divergence` line) landed with `63ee8b4a` ("the layer modifier is host-authoritative"; the member replays the host's decision) and was last changed by `32fd0ebd` ("rewind the layer-modifier decision to the segment start") — both this repository |
| The residual-modifier clear at a layer boundary | `WorldGeneration.world.ResetLayerModifiers()` with the `[LayerMod] non-none layer — cleared the previous layer's residual modifiers` line, landed with `c3c2df11` (the tutorial/debug layer-modifier residual fix) and moved by `0e0665a4` (the GameAdapter split) — this repository |
| The trigger | `skiplayer` is the game's own console command: the word appears nowhere under `src/`, and the run sends it through CUO's console action |

So the diagnostic, the host-authoritative modifier model and the segment/adoption behaviour around a layer
change are ours; only the command that performs the debug skip is native. That makes the hazard this
repository's to act on — an external observation is not the whole story.

## What is not known yet

1. Which way the causation runs: the members leaving the world may be a consequence of the divergence, its
   cause, or a third effect of a layer change the game's debug path performs outside the generation
   boundary CUO expects. **Still open** — see `todo/layer-change-member-recovery.md`.
2. Whether an ordinary layer-by-layer descent (the elevator, not the debug skip) reproduces any of it.
   **Still open.**
3. Whether the warning is emitted once per periodic world-item snapshot with no bound at all: the growth
   figure suggests a per-cycle line for minutes, but the emission path has not been read yet. **Answered
   2026-10-06** — see *Landed*.

## Landed (2026-10-06)

Item 3 of *Required work* (the emission path) is answered and item 2 (bound the diagnostic) is done; the
attribution the batch recorded was corrected on the way, and both corrections are measured rather than argued:

- **The warning is emitted once per ARRIVING SNAPSHOT** (`LayerModifierSync.ApplyIndex`, reached from both
  the periodic world-item snapshot and the item snapshot), and that stream is the 5-second keyframe
  (`AdaptiveStreamId.WorldItemSnapshotStream`: `BaseHz: 1`, `BaseIntervalMs: 5000`, `MaxIntervalMs: 10_000`,
  and the interval wins over the Hz) — measured in the surviving log at 8.3-second gaps, i.e. a few dozen
  lines over the four minutes the batch ran, not the 2,400 this ticket first claimed. The first draft of that
  figure read it off the 10 Hz item MOVEMENT stream, which never reaches `ApplyIndex`; the correction's
  direction is unchanged (the warning is even less able to fill 33 MB than claimed), and the wrong number was
  withdrawn from every document that had copied it.
- **The volume is the item follow pump's per-frame correction line.** `[ItemPhysics] settle` is written at
  Information inside the per-frame ease branch, one line per item per frame while a copy's gap to the host's
  state does not close — which is exactly what a diverged world looks like. In the client log that survived
  (the storm's own log is gone: that client was restarted and its current log belongs to batch `20261006-h`,
  so this is the same shape and not the same event) it is 4,445 of 7,368 lines, with `[Fluid] region` second
  at 415.
- The January [inventory follow-up](../done/character-inventory-order.md)
  replaced the item correction windows. The following describes the October build.
- **Both were bounded in October**, without weakening the detector and without touching the wire or a save shape: a
  repeatable diagnostic asks `LogRepetitionGuard` — one window per SUBJECT, so an unchanged fact costs a
  bounded window of lines and its end reports what the window swallowed, while a subject that moves reports
  again — through `ItemDistanceLog` for the two per-frame correction lines (whose subjects are
  (item, distance band) and whose `Finished` re-arms the window when a gap closes, so a divergence that
  returns is news again), directly for the two snapshot diagnostics, and for the 10 Hz fluid region receive
  handler, which now reports a rectangle's first regions at Information and repeats at Debug.
- **Pinned by** `tests/CasualtiesUnknownOnline.NormativeGates.Tests/LogVolumeGateTests.cs` (the producers'
  bodies read as syntax — the log must be GATED by the window, not merely preceded by it — the handler's
  Debug path matched as a call, three census floors and three matcher theories with positive and negative
  samples; mutation-checked by replacing the settle line's window call with `if (false)` and reading the red)
  and `tests/CasualtiesUnknownOnline.Tests/Items/LogRepetitionGuardTests.cs` (the window's, the counter's and
  the shell's contract, 16 cases). Fact sheet:
  `docs/evidence/selfchecks/items/layer-change-warning-storm-selfcheck.md`.
- **This cycle's independent review found the first three defects of this record** — the wrong cadence figure
  (the one above), a sentence claiming a flush the code did not do, and the missing re-arm on resolution —
  plus the gate's two matchers that did not do what they said. All five are fixed in the same change rather
  than deferred, which is why the wording of this section and the gate's own assertions are the shape they are.
- **Item 4's family sweep is bounded by a census, not by a rate model**: the gate pins the sites this cycle
  read, and a new per-frame or per-10-Hz Information line elsewhere is caught when it is named there — the
  census floors make a renamed producer loud instead of silent, which the self-check states as a limit.
- **The runtime delivery of item 2 was left to the next batch by this cycle, and that batch ran it**:
  `## Acceptance readings (batch 20261007-a)` below reads the row — the log growth as a size, and the
  members' staying in the world — and rejects both halves of the row while confirming this cycle's bound.

## Acceptance readings (batch `20261007-a`, 2026-10-07)

The batch drove the row on three clients — operator = physical-machine host, both members = sandbox guests —
three times in one session, the attempts differing only in whether a member's inbound dispatch was parked
through the change. Full reading and evidence pointers:

1. **The row's first expectation fails.** With the park ineffective (attempt 1, a 0.1-second window) and with
   no park at all (attempt 2) BOTH members were out of the world at +5 s (`inWorld: false`; attempt 2's
   `container-read mode=local` answered `no-local-body` at +4.2 s). With one member's inbound parked for
   9.4 s (attempt 3) that member held its body and its carried item while the unprotected one was still out
   at +60 s and answering `no-local-body`.
2. **The row's second expectation fails, on a producer this cycle did not name.** The third client's log grew
   8.796 MB in ~90 s — 58,148 of its 58,960 lines are
   `Remote body: no Body component in "Experiment" clone.` — and a further 10-second sample measured
   1.212 MB / 10 s = 7.25 MB/min at 639–866 lines/s, still climbing when the session closed (the census
   artifact the batch took afterwards reads **82,618** such lines of its 83,459 for that client since the
   mark; an earlier draft of this list said 82,034, which the artifact does not support), against
   ~8.2 MB/min before the fix. Filed as
   `done/remote-clone-warning-storm-on-member-dropout.md`.
3. **What this cycle bounded IS bounded on the real shape**, which is why this rejects the row and not the
   fix: `[ItemPhysics] settle` read 14 and 13 lines (was 4,445 of 7,368), `[Fluid] region` 5 and 7 (was 415),
   `[LayerMod] baseline divergence` 0–3 lines across the three attempts (the corrected 5-second keyframe
   cadence), and no client logged `[ERR][Unity:Exception]` in any attempt.
4. **The exit has a trigger and it is on the message path.** The attempts differ only in the park: held
   inbound, the member stays; not held, the member leaves. That is the answer `## What is not known yet`
   item 1 was waiting for, and `todo/layer-change-member-recovery.md`'s record carries the reading.

## Acceptance readings (batch `20261007-c`, 2026-10-07)

The batch re-drove the row on three clients with BOTH members' inbound parked inside ONE command (arm host,
guest and alt → `skiplayer` → an explicit 9-second hold → disarm), which is the gap batch `20261007-a`'s
Limits named, and read the family's third producer in the same session on an unparked control attempt. Full
reading and evidence pointers: [recorded checks](#verification-by-build).

1. **The row passes.** At +16 s and +34 s after the change both members read `inWorld: true` with
   `container-read mode=local` answering `localCount: 1` — the same `emergencylight` they carried into the
   change — and both window frames show the loaded world with the other peers' name tags. The two parks
   were armed for 13 s (members) and 11 s (host), inside the 15-second black-window ceiling, and both
   layer advances (the driven one at 11:23:50.783 and the game's own follow-up at 11:23:59.881) fell inside
   the window.
2. **The control attempt keeps the fixture honest.** Minutes later in the same session, the same command
   with no park dropped both members (`inWorld: false`, `localCount: 0` at +6–9 s) and they returned on
   their own inside 30 s, so the row's pass is the park's doing and not a change in the game's behaviour.
3. **The growth stays a size, not a rate.** Attempt A's census since its mark read 0.261 / 0.452 / 0.396 MB
   for host / guest / alt over ~45 s (0.35–0.6 MB/min) with `no Body component`, `not found in scene`,
   `[Fluid] region` and `[LayerMod] baseline divergence` all at 0, and `[ItemPhysics] settle` at 0 / 69 / 4 —
   the window is per (item, distance band), so a copy whose band moves reports again, and the excerpt shows
   each subject stopping at `repeat 7` with a `1 subject(s) held back` note.
4. **The family's third producer is bounded on the same shape** — 3 lines per (member, failure) subject plus
   one summary per run, read in `done/remote-clone-warning-storm-on-member-dropout.md`. No client logged
   `[ERR]`, `[ERR][Unity:Exception]` or any `Exception` line in either attempt.

## Required work

Status of each item after the 2026-10-06 cycle:

1. **Attribute it first** — **partly done**: the storm's volume and the warning's cadence are attributed from
   the batch's record, its artifacts and the client log that survived. The member's exit is NOT attributed
   and moved to `todo/layer-change-member-recovery.md` (item 2 there is the red-first reading).
2. **Bound the diagnostic** — **done** (see *Landed*): the runtime row was read by batch `20261007-c` and
   the two producers this cycle bounded held on the real shape (`[ItemPhysics] settle` 0 / 69 / 4,
   `[Fluid] region` 0, `[LayerMod] baseline divergence` 0), and the family's third producer is bounded and
   read in `done/remote-clone-warning-storm-on-member-dropout.md`.
3. **Recover the member** — **open, moved** to `todo/layer-change-member-recovery.md`, with the reason: the
   cause of the missing body is unknown, and a recovery written before the reading would be a guess.
4. **Audit the family** — **done for the sites this cycle could name**, and stated as a census rather than a
   rate model: every per-frame or per-arriving-message Information line in the read surface is now either
   behind a window or demonstrably low-frequency (the trader state stream, the 5-second world-time resend,
   the 1 Hz character snapshot). A NEW high-frequency line elsewhere is caught only once it is named in
   `LogVolumeGateTests`; `done/steam-transport-send-limit-runaway.md` stays its own ticket.
5. **Real-machine acceptance** — **ran as batch `20261007-a` (rejected) and batch `20261007-c` (passes)**:
   the c batch's parked attempt holds both members in the world with their carried item and its unparked
   control still reproduces the dropout, see `## Acceptance readings (batch 20261007-c)` above. The
   remaining layer-descent and recovery questions live in `todo/layer-change-member-recovery.md`.

## Non-goals

- Removing or weakening the divergence detector: it caught a real defect once and stays.
- Guarding the debug skip command itself: it is the game's own console command.

## Verification by build

- **2026-10-07, build `2675221cc`**. Repeat with `container-read`. Cases — 2 failed, 1 passed.
  - Failed — The staging re-drives with the members staying in the world. Attempt 1: and both read `inWorld: false` at +5 s (00:14:12). Attempt 2: `inWorld: false` and answering `"error": "no-local-body"` at +4.2 s.
  - Failed — The client's log growth read as a size is bounded. Attempt 2: `[ItemPhysics] settle` **0** lines in both clients. `[LayerMod] baseline divergence`: 0 (attempt 1), 1 + 1 (attempt 2), 3 + 2 (attempt 3) — the 5-second keyframe cadence this cycle corrected. Zero `[ERR][Unity:Exception]` in all three attempts and all three clients.
- **2026-10-07, build `870caeadd`**. Repeat with `container-read`, `game-console`, `net-receive-blackout`. Cases — 3 passed.
  - Passed — A consecutive layer change with BOTH members' inbound parked leaves both members in the world with a local body.
  - Passed — Each client's log growth, read as a size, is bounded. The fixture still reproduces the dropout, so attempt A's pass is the park's doing and not a change in the game's own behaviour.
