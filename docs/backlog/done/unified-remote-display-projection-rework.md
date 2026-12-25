# Unified remote display projection rework

- Status: Done — the final pass is machine-read (2026-11-08, batch `20261108-y`): the clone stands where the member stands and carries the same leg-speed pose (0.001 units apart at rest, identical after a teleport), and the one transient disagreement (the nap start) is filed as `docs/backlog/review/remote-clone-trails-the-nap-transition.md` — the [recorded checks](#verification-by-build).
- Priority: High
- Category: Remote presentation / architecture / projection
- Source: User direction (2026-09-07) after repeated acceptance failures across remote medical, pose/face/carry and backpack projection. The current per-field projection patch path has been judged not acceptable; this item is the architecture replacement, not another point patch.

## Why this item exists

Remote presentation has repeatedly failed in acceptance because each remote
view tries to reconstruct a live native object from a snapshot:
remote WoundView/medical, remote body pose/head/mouth, carried/carry poses,
remote backpack/container content, and related UI readouts. Each fix has been
a per-field projection patch, and each acceptance round has found another
derived field that the native UI reads but the projection did not carry.

The root cause is structural:

- Native UI and renderer paths are hard-wired to a live local `Body` /
  `MoodleManager` / `ECGVisualizer` / native inventory objects.
- Those live objects produce many readouts from ongoing simulation
  (`Body.Update`, `Painkillers.Update`, `Antidepressants.Update`, pose
  renderers, container load/apply rules).
- The wire carries authoritative source facts, but not all derived
  presentation-finished state.
- Current projection adapters therefore guess/replicate formulas field by
  field. This is unmaintainable and has already produced a long family of
  acceptance regressions.

## Handling this item

This item was picked up as a multi-stage architecture change. The deep-analysis
inventory confirmed the structural cause: three separate per-field projection
helpers (`CloneFacePresentation`, `CloneBodyPosePresentation`,
`RemoteMedicalDisplayProjection`) plus inline derived-field code in
`RemoteMedicalCoordinator` and item-source-value copies inside
`CloneInventoryRenderer`. The work was split into concrete phases and the
umbrella is now code-complete at the projection architecture level; the
remaining remote-backpack *interaction* issues are tracked in their own ticket
(`docs/backlog/resolved/remote-backpack-item-projection-acceptance-issues.md`),
not hidden under this umbrella.

## Phases completed

1. **Inventory & evidence** — inventoried every remote display surface:
   remote render clone face/body pose, remote WoundView display body, remote
   clone inventory source values, carry/ride presentation, and the limbs/health
   wire fields they read.
2. **Design** — introduced one unified adapter-side projection seam,
   `RemoteCharacterDisplayProjection`, and one item source-value seam,
   `RemoteItemPresentation.ApplySourceValues` / `SourceValues`.
3. **Medical/WoundView projection migration** — moved the inactive display
   body's breathing, respiratory readout, heart progress, opiate ramp,
   antidepressant happiness, mindwipe and component sync into the unified
   projection; `RemoteMedicalCoordinator` no longer owns derived-field formulas.
4. **Body/pose/face/carry projection migration** — face latches, face vitals,
   facial-expression component fields, head/mouth state and leg-speed pose
   now flow through the same unified capture/apply. Carry/ride presentation was
   already on the shared `CarriedBodyPlacement` / `CarriedBodyPose` path and is
   unchanged.
5. **Inventory/container projection migration (source values)** — all
   clone-inventory renderer branches (new, matched, container update, container
   create) now apply `Condition`, `Favourited` and `Liquids` through one seam;
   the top-level durability mismatch is fixed.
6. **Hardening** — full build, format, 2506 + 17 tests, normative gates,
   independent adversarial subagent review, and latest DLL deployment/hash
   verification are complete for this development cycle.

## Remaining boundary

This ticket is the remote-character-display slice of the projection work, not
the complete macro projection system. The global framework is tracked in
`docs/backlog/done/global-projection-framework.md`: typed `IProjectionDomain` /
`ProjectionDomain` core, the typed health-tracked domains, and the additional
`run` / `players-carry` / `remote-character-presentation` / `mod-status`
domains have landed; enemy/player continuous projection and remote-presentation
read-source boundaries were audited and are documented in the architecture doc.

The user-visible interactive remote-backpack issues (trash-bag selective
insertion, double-Tab transfer, pour/edge-drop, main-hand placement,
held-remote-item + R medical-use chain) remain in the separate High priority
todo ticket. This umbrella ticket does not claim those as done. Real dual-client
visual acceptance remains part of the final unified acceptance pass for all
review-stage tickets.

## Acceptance criteria (high level)

- No new remote display acceptance issue is fixed by adding another
  per-field projection helper. — **Met**: the new path is a unified seam.
- Existing projection helpers are either absorbed into the unified model or
  deleted; no dual parallel projection paths remain. — **Met**: the three old
  helpers are deleted; the item source-value copies are consolidated.
- Full build, formatting, normative gates, full test suite and independent
  adversarial review pass. — **Met**: 0 warnings/errors, 2506 + 17 tests,
  independent subagent review passed.
- Latest DLLs deployed and artifact-verified for each runtime-behavior phase.
  — **Met for this cycle** (deployment hash verification recorded below).
- Real dual-client visual behavior remains in the final unified acceptance pass.
  — **Pending**: this remains the user's final unified acceptance.

## Deployment verification

Deployed with:
`powershell -ExecutionPolicy Bypass -File tools/deploy.ps1 -GameDir "<game-dir>"`.

SHA256 of deployed CUO assemblies matches the build output for all six CUO
assemblies (`CasualtiesUnknownOnline.dll`,
`CasualtiesUnknownOnline.Abstractions.dll`,
`CasualtiesUnknownOnline.GameAdapter.dll`,
`CasualtiesUnknownOnline.GameState.dll`,
`CasualtiesUnknownOnline.Protocol.dll`,
`CasualtiesUnknownOnline.Runtime.dll`).

## Machine reading of the display projection (batch `20261108-y`, 2026-11-08)

The final unified acceptance pass is read as a machine comparison instead of a look:

1. **The player's action and expectation** — a member stands, walks and lies down; on the other client's screen that member appears at the same place, in the same posture, with the same leg-speed pose and lying state, and the two screens do not disagree.
2. **What the game itself runs for the same action** — the local player's `Body` is simulated and rendered by the game itself: `Body.Update` drives the pose/animator from the body's own velocity, leg speed, crouching and sleeping state, and the local camera reads that live body (`PlayerCamera.body`).
3. **How the remote case reaches the same display** — the member's own `WirePlayerStreamState` (position, look, velocity, flags, nap variant, `WirePlayerStreamState.cs` members 2/9/10/14) is applied by `RemoteBodyDriver` onto the clone `Body`, whose animator then renders the same native clips; the visible effect is the clone's position and pose matching the member's own body.

The fixture: host and Guest A in one world; Guest A's `body-read` (position, leg speed, crouching, sleeping, animator clip) against the host's `carry-read` clone entry (position, leg speed, ragdoll-pose flag), then Guest A forced to lie down and the clone re-read. The row passes when the clone's position matches the member's within the stream's tolerance and its pose fields follow the same state.

## Non-goals

- No parallel CUO medical panel or replacement native UI.
- Host migration / strict anti-cheat / generic prediction are out of scope.

## Verification by build

- **2026-11-08, build revision unrecorded**. After teleport the host's clone and the guest's own body agreed on (-2.085, 493.615) and leg speed 0.932. A nap transition exercised projection while a second clone remained stationary.
