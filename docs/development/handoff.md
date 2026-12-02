# Maintenance handoff

The December 2 handoff starts from `08f83a739` on `master`. The playable
co-op candidate for game version 1.0.2 was built from `df7dd2aeb`.
Read the [working agreement](../../AGENTS.md) first, then use this page to
find the current evidence, choose the next task and bring up verification.

## Start here

1. Check `git status --short --branch` and `git log -1 --oneline` against the
   checkout you will edit. Read the [backlog](../backlog/README.md) for active
   tickets and the [release adaptation audit](release-baseline-audit.md) for
   observed gaps. At handoff, Todo, In progress and Review contained no
   tickets. The Future section is optional work and the Watchlist tracks
   longer-term observations. The [architecture debt ledger](../architecture-debt.json)
   was empty after the character and item service split.
2. Follow the [architecture map](../architecture/current.md) and
   [design index](../design/INDEX.md) for the system being changed. Trace a
   defect from the player action through the native game, adapter and domain.
   Confirm which client owns the affected decision before changing the path.
3. Read the [acceptance instructions](../acceptance/AGENTS.md) before live
   work. This checkout also has ignored `AGENTS.local.md` files at the root
   and under `docs/acceptance/` for installations, routing and local evidence.
   When changing agents, pass the root instructions and this handoff as the
   first reading. Use the active workflow in the checkout.

## Candidate and measured coverage

The verified Steam game build is `26666273`. The installed
`Assembly-CSharp.dll` and build reference have SHA-256
`48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1`.
The game reports assembly version `0.0.0.0` across different builds. Check
the binary hash and the native source version before relying on a dated
reading. The formal-version audit compared the Demo, 1.0 and 1.0.2 native
sources and links findings by game system. [Release adaptation audit](release-baseline-audit.md),
[game update runbook](game-update-runbook.md).

| Verification | Artifact and result |
| --- | --- |
| Code | Solution build and format verification passed. 6,832 behavioral tests and 842 repository checks passed. Build emitted two existing `MSB3270` Steamworks.NET architecture warnings. |
| Latest complete milestone | `release-milestone-20261201-03` on `1dae6011f` ran all 69 cases and passed 67 in 1,235.0 s through cleanup. Failed cases were `world-census` after descent and `last-layer-gate` at cargo extraction. Three-player Continue, host crash recovery and cargo reconnect all passed. |
| Candidate core | `core-candidate-20261201-02` on `df7dd2aeb` passed 9/9 in 179.4 s through cleanup. |
| Candidate focused | The original failing layer baseline, census, Continue, late join and cargo reconnect passed 5/5 in 173.4 s. A separate boxed pair passed fresh descent, census, lab surgery, ending and endless reset 5/5 in 233.8 s. These runs cover both milestone failures. |
| Candidate Steam ZIP | Two owning Steam accounts installed the same 42-entry ZIP in isolated copies, joined one world and loaded Music Share. Both verified 317 native patch targets and logged zero errors. Elapsed time was 39.6 s. The two-account check is opt-in. |

The core and focused runs are the exact-build acceptance for `df7dd2aeb`.
The latest single full run used the preceding product build. See the
[December milestone results](../evidence/verification.md#december-1-milestone-follow-up)
and [packaged install evidence](release-baseline-audit.md#clean-release-install).
Candidate qualification produced a local ZIP for testing.

## Recent changes to understand

| Area | Decision and regression |
| --- | --- |
| Stock building placement, `df7dd2aeb` | Native structure placement initially spawned dynamic Ground colliders that drifted before entity-placement queries. A medical crate changed the first animal-corpse overlap and shifted later random draws. The adapter holds only newly generated structure bodies through placement and releases its added constraints on exit. Host baselines carry the mode, and older saves replay their original mode until the next layer. The fixed seed gave 2,195 buildings on both clients. [Stock building ticket](../backlog/done/1.0-stock-buildings-diverge-after-descent.md) |
| Cargo reconnect, `794fb72f3` | A valid empty item list still carries character state, including embedded cargo. An IP identity can adopt its prior snapshot once its old transport link is gone, even if the roster still says InWorld. Re-entry was checked with the same body and no carried items. [Cargo ticket](../backlog/done/1.0-cargo-pod-advances-a-guest-alone.md#empty-inventory-on-ip-reconnect) |
| Moving pistons, `26df164b6` and `482c64890` | Contact with a horizontal piston is local to the body. The host owns displacement of shared ground items. The staged probe verified guest-only extension and reconvergence after host motion. [World objects design](../design/game/world-objects.md#horizontal-pistons-in-102) |
| Bundled mods, `1dae6011f` | Debug deployment and the player ZIP use the same manifest in `tools/bundled-mods.ps1`. Music Share needs `CasualtiesUnknownOnline.BulkTransfer.Core.dll`. The example mod is a developer fixture and Pinyin Search is included in the player ZIP. [Clean install evidence](release-baseline-audit.md#clean-release-install) |
| Acceptance fixtures | Worlds reads the visible language and complete labels. Radiation measures a simultaneous sample after initial alignment. Bandaging uses a treatable wound. Lab surgery uses the native grab, drag and hose controls, with the drag reaching beyond the game threshold. [Milestone fixtures](../evidence/verification.md#december-1-milestone-follow-up) |

The Game Adapter binds native game types. The deterministic kernel owns
replicated state, the host authors the shared world and each client judges
its player's local view, input, body and timeline. The public mod contract
lives in `CasualtiesUnknownOnline.Abstractions`. `Stable` is supported,
`Experimental` and `Advanced` have limited support, and patches against
implementation assemblies have no stability promise. [Mod API](../en/reference/mod-api.md),
[modification policy](../en/reference/modification-policy.md).

## Development and live checks

Use the commands from the [working agreement](../../AGENTS.md) for the
solution build, tests and formatting. Some .NET Framework driver fixtures
use a loopback `HttpListener`. A restricted test runner previously failed
while opening that listener. Confirm the test host and error before
diagnosing product behavior.

For a live check, choose the cases, run preflight, deploy to an explicit test
install and verify the embedded Git identity. Use `tools/deploy.ps1 -Acceptance`
for the test driver and `tools/package-release.ps1` for the player ZIP.
Deploy from a clean committed tree. See the [acceptance runbook](../acceptance/workflow.md)
for commands and options, including `run --suite core`, `run --suite all`
and `run-pairs`. Use a unique output path, preserve the managed clients'
per-client logs and distinguish setup time, case time and cleanup.

- During development, run focused cases for changed behavior. Core is the
  routine live and release-candidate check. Eight minutes is the desired
  full-suite budget for routine use. Current full sweeps belong at milestones.
  [Suite timing and case coverage](../backlog/done/1.0-one-acceptance-run-covers-every-case.md).
- The four-client runner launches both compatible pairs together, mutes
  them, starts their windows behind existing work and tiles the primary work
  area. Confirm cleanup and display restoration. Four clients reached 311 MiB
  of available RAM on the test machine in a historical run. Compare elapsed
  times and use serial execution when local load makes parallel timing worse.
  Some rows require a third player or restart and run as deferred cases.
- Acceptance probes execute on the Unity game thread. Keep them bounded and
  use game state or product events to wait from the runner. Read each
  client's own timestamped `BepInEx/logs/latest.log`. Confirm locale
  resolution before judging labels, and capture the affected client when
  the assertion is visual.
- Protect the user's running processes, personal install, saves, audio and
  display settings. Validate the ownership and exact path of any artifact
  before cleanup. Use recoverable moves for confirmed old artifacts.
  The pre-handoff partial backup has tracked revision `895f80871` and a
  verified Git object store. Its ignored material is of unknown completeness
  and its symlink placeholder is incomplete. Use Git for the tracked baseline.

## Remaining investigations

1. **Capture a natural boxed-host generation stall.** The last candidate
   progression run passed with a boxed pair. The intermittent stall remains
   open as an investigation. On recurrence retain the managed run's last
   progress rows, per-client phase and log tails, and local thread dumps.
   Compare with a Steam-initialized desktop host running IP direct before
   drawing a product conclusion. [Interruption capture](../acceptance/workflow.md#1-entry-and-scope).
2. **Extend multiplayer profiling to active play.** At native 2560 × 1600,
   a stationary single host improved from 7.612 to 6.153 ms mean frame time
   after redundant scene scans were removed. In a stationary 1280 × 720
   two-client IP run, guest item follow fell by about 5% with no whole-frame
   change outside the sample spread. The host captured 81 enemies per frame
   in 0.530 ms, of which 0.442 ms was native reads. Keep the current cadence
   as the comparison baseline. Use movement, combat or dense shared-item
   activity for the next measurement, and measure both sides before choosing
   a change. [Runtime frame baseline](runtime-frame-baseline.md).
3. **Close any interaction gap needed for the next release.** The audit
   names the missing remote nested-bag UI frame, teammate blood draw and
   cargo-specific actions, and the limits of staged piston coverage.
   Prioritize new findings that block normal play or lose player progress.
   [System coverage](release-baseline-audit.md#system-coverage).
4. **Set the protocol release boundary when publishing the first official
   release.** `ProtocolVersion.Current` is still `UnreleasedBaseline`.
   Follow decision 241 for recording pre-release wire changes and for
   starting version bumps at the first official release. Run core and the
   required milestone coverage for the release artifact. [Active decisions](../decisions/active.md),
   [protocol](../architecture/protocol.md).
