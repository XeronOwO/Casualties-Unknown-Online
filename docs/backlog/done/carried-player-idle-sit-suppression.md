# Suppress native idle-sit while a player is being carried/piggybacked

- Status: Done
- Priority: Medium
- Acceptance (20260930-e): row 5 `pass` (the remote-clone sit-end transition)
  (batch `20260927-d`: rows 1/3/4 `pass`, row 2 a residual)
- Category: Player interaction / carry-piggyback body pose
- Source: User report (2026-09-04) — a carried character can sit down after a long period without input.

## Landed

Introduced a single pure carried-ride pose rule (`CarriedBodyPose`) and applied it across the
whole presentation family:

- The rider's own client never publishes `Sitting=true` while carried.
- The carrier-side rider clone is marked as a carried rider and never replays the native sit
  clips from the entity stream.
- A body that was already in `ExperimentSit`/`ArmsSit` when carry began is actively returned
  to the `Grounded`/ride presentation instead of lingering.
- The carried-ride `idleTime` is held at zero every frame, so the native sit condition cannot
  begin accumulating.
- The general remote-clone sit-end transition now restores `Grounded` too, fixing the same
  linger class for every stationary remote proxy, not only carried riders.

No carry authority, wire protocol, or release semantics changed.

Selfcheck: `docs/evidence/selfchecks/players/carried-idle-sit-suppression-selfcheck.md`.

## Remaining family gap (closed)

The carried-rider slice has since been extended to the carrier half: a player
can no longer sit down while carrying someone. The carrier-side implementation
and evidence are tracked in `done/carrier-sit-while-carrying.md`.

## Verification by build

- **2026-09-27, revision `72fdb446`**. Cases — 3 passed, 1 reserved for judgment, 1 unverified. `v2/v3`: the rider's `idleTime` stayed `0.006` and its clip stayed `ExperimentAirUpForward` (ride pose, not a sit). Judgment reserved — The carrier-side rider clone never replays the native sit clips. A person should confirm the seated-looking clone never appears.
  - Passed — A body already in `ExperimentSit`/`ArmsSit` when carry begins returns to the ride presentation.
  - Passed — The carried-ride `idleTime` is held at zero every.
  - Unverified — The general remote-clone sit-end transition now restores `Grounded` for every stationary remote proxy. This run never put up a stationary, non-carried remote clone that had to end a sit; what would close it: a scenario where a peer sits and stands outside any carry relation, read from the other client.
- **2026-09-30, build `751b6a915`**. Cases — 4 passed, 1 reserved for judgment.
  - Passed — The rider's own client never publishes `Sitting=true` while carried. Judgment reserved — The carrier-side rider clone never replays native sit clips.
  - Passed — A body already in `ExperimentSit`/`ArmsSit` when carry begins returns to the ride presentation.
  - Passed — The carried-ride `idleTime` is held at zero every. A stationary non-carried body (the third client's own body) sat natively while the host watched its clone.
