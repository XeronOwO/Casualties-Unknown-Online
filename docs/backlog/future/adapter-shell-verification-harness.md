# Adapter-shell sync paths have no automated verification (game-in probe harness)

- Status: Future (deferred by user decision 2026-09-09)
- Priority: Low
- Category: Verification tooling
- Scope: Address the limits of automated verification outside the running game identified in `done/runtime-entity-spawn-backfill.md` and earlier deliveries.
- Related: `done/runtime-entity-spawn-backfill.md`, `docs/evidence/test-parallelization.md`

## Promotion recorded 2026-09-27

The user's 2026-09-27 instruction — build the agent's own acceptance workflow so the tickets in
`review/` are accepted automatically — is the promotion trigger the deferral note below was waiting
for. This ticket's live-game half (a scripted in-game probe and a dual-client automation harness) is
carried by `done/agent-acceptance-workflow-foundation.md` stages 2–3 (its Stage 1 landed 2026-09-27),
together with the
dependency handling (`docs/acceptance/`); its structural half already moved to
`done/game-update-contract-toolchain.md`. This file stays as the record of the boundary that the
acceptance workflow now replaces; it is not a second work item.

## Deferral note

Deferred by decision: the current verification standard for adapter-shell paths is code
review plus the user's unified dual-client acceptance pass, and that is accepted. This item
is NOT a work item and is not included in handoff prompts; promote it to `todo/` only if
adapter-shell regressions keep reaching the user's acceptance step (a clear need appearing
is the promotion trigger).

## Split recorded 2026-09-20

The 2026-09-20 review proposed raising this ticket to High. That is the wrong lever: this ticket's
deferral reason is a CAPABILITY boundary (it needs a live Unity world), not a priority, and raising
the priority would not make the live-game half runnable. What the review actually asked for splits
into two halves, and the automatable one moved out:

- the **structural half** — a machine-comparable snapshot of the game assemblies, a classified diff
  between two builds, offline replay and a boot probe — is now `done/game-update-contract-toolchain.md`;
- the **live-game half** — a scripted in-game probe (entity identity, transform, health recorded for
  a scenario) and a dual-client automation harness — stays HERE, and its deferral reason is
  unchanged.

## Problem (evidence)

A recurring class of adapter-shell behaviour cannot be exercised by the test host,
because it needs the live Unity world. Current examples (all named as "code-reviewed
only" in their tickets):

- the runtime-entity creation materialization, the `RuntimeEntityCreation` stamping and
  the death-hook key read (`src/CasualtiesUnknownOnline.GameAdapter/World/EntitySpawnSync.cs`),
- the deferred geyser report/apply queue (`EntitySpawnSync.FlushReports`/`FlushApplies`),
- the enemy runtime-spawn materializer
  (`src/CasualtiesUnknownOnline.GameAdapter/Character/EnemySyncCoordinator.RuntimeSpawns.cs`),
- the mod template materializer and its half-built-instance cleanup
  (`RuntimeEntityFactory.cs`, `UtilsCreateCustomPrefabPatch.cs`).

Those paths are covered by code review plus the unified dual-client acceptance pass only.
That is a documented, accepted boundary today — but it means a regression there is found by
the user, not by the gate, and several deliveries have carried it as their residual.

## Goal

Build the minimum game-in verification seam that turns "code-reviewed only" into
"machine-checked", e.g.:

- a probe that records entity identity / transform / health snapshots to a file for a
  scripted scenario, asserted by a test or a `tools/` script, and/or
- a dual-client automation harness (scripted input + screenshots) for the acceptance
  scenarios the user currently performs by hand.

## Acceptance

- At least the E3 adapter-shell paths are covered by an automated, repeatable check that
  fails on a regression (demonstrate the red).
- The check is runnable from `tools/` or a test trait and documented under `docs/evidence/`.
- Until it exists, every ticket that relies on adapter-shell paths must name the exact
  unverified branches and the acceptance step that covers them (E3 is the template).
