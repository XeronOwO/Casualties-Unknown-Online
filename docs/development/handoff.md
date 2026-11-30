# Maintenance handoff

Use this page when resuming inherited maintenance. The initial repository
revision was `895f80871` with a clean tracked tree. The [working agreement](../../AGENTS.md)
replaces the earlier numbered workflow.

## What to carry forward

- The [architecture](../architecture/current.md) and [active decisions](../decisions/active.md)
  own game and network semantics. Confirm host and member ownership when
  diagnosing a visible divergence. Work from the native action through the
  adapter and domain before proposing a fix.
- Acceptance probes execute on the Unity game thread. Send bounded reads or
  writes and let the runner wait on a game or product signal. Use CUO's
  timestamped `BepInEx/logs/latest.log` or a run's stopwatch for timing.
  BepInEx's un-timestamped output provides event order.
- Match native API investigation to the exact game assembly being used.
  The earlier handoff observed differing game and reference builds despite
  equal assembly version fields. The [game update runbook](game-update-runbook.md)
  describes what to compare. Confirm the current versions before using
  dated native findings.
- When labels are showing keys, verify the selected language file and
  loaded labels on the affected client before trusting visual assertions.
  The historical sandbox symptom came from a content pack name saved as
  the locale. Use per-window frames and keep the user's foreground stable.

## Open work and evidence

- The [release adaptation audit](release-baseline-audit.md) matches the installed game to the reference and native source, records the milestone and focused findings, and lists the remaining release checks.
- The [acceptance duration ticket](../backlog/done/1.0-one-acceptance-run-covers-every-case.md)
  owns the eight-minute target and traces restore, re-entry and setup costs.
  Its first-order readings predate the handoff revision. A focused green
  save/continue row provides evidence for its own scenario only.
- The [row rebuild ticket](../backlog/done/1.0-rebuild-each-acceptance-row-from-the-game.md)
  records the review of the case corpus. Use the current registered cases
  and the ticket for coverage. Historical memory counts describe their
  own revisions and runs.
- The [transport handover ticket](../backlog/done/1.0-transport-handover-identity.md)
  records the two-account Steam and IP result and the opt-in conditions.
- The [character and item service split](../backlog/done/1.0-split-character-data-and-item-authority.md)
  retired the last two entries in the [architecture debt ledger](../architecture-debt.json).
  The [backlog](../backlog/README.md) lists inherited product and test debt.
  Use the current code and a measured read before reopening resolved work.
  The [acceptance runbook](../acceptance/workflow.md) also mixes commands
  with dated investigations, so use the matching section when executing a run.

## Toolchain findings

- A solution build completed with two `MSB3270` warnings for
  `Steamworks.NET` in Runtime and the main test project.
- The .NET Framework driver fixtures start an `HttpListener` on loopback.
  The restricted runner failed in its constructor. All 6,764 main tests
  passed in the unrestricted runner.
- The inherited `IDE0005` and `IDE0022` findings in the adapter, Runtime,
  and test files were corrected in the style cleanup. Whole-solution
  format verification then exited successfully.

The original project memory and the local rule history are available in the
ignored handoff archive on the maintainer's checkout. Use them to recover
context or exact wording. The project sources above own current status.

The pre-handoff sibling directory marked `.partial` retains revision
`895f80871`. Its Git object connectivity check passed. Its worktree has
an empty placeholder where that revision stores a `CLAUDE.md` symlink,
and the completeness of ignored material is unverified. Use Git for an
exact checkout of the tracked baseline.
