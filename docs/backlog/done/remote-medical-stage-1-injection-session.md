# Remote medical parity — Stage 1: medical operation session + real-time injection

- Status: Done — every row is read on the deployed artifact; row 20 now reads from the handshake the host rejects (batch 20261106-o on `0.1.0+e0727f8f`, and a real old build launched in a box is refused by a named dimension (batch 20261107-w
- Acceptance (20261023-b): rows 1-7, 9, 12-19, 21 and 23 pass on the deployed artifact
  (`0.1.0+d960f05f…`); rows 8 (operator disconnect), 10 (target disconnect), 20 (mixed CUO versions) and
  22 (lobby close with a session in flight) stay `unproven` — the live staging was not reached, and the
  batch's focused suite (`MedicalOperationSessionServiceTests`, 9/9) is the behavioural evidence for the
  two disconnect shapes.
- Acceptance (20261024-a): rows 8, 10 and 22 PASS on the deployed `0.1.0+9c350df3…` — the operator quit
  mid-injection (`terminal Disconnected: committed 5.00 ml`, claims released), the target quit
  (`terminal Disconnected: committed 3.00 ml`, no further dose applied), and the host left with a session in
  flight (`Session ended`, registry cleared). Row 20 (mixed CUO versions) remains `unproven`: no old-version
  artifact exists on this machine to launch.
- Acceptance (20261107-w): row 20 PASSES with a REAL old build — commit `3005409c` exported and built in a scratch
  tree, launched in the alternate sandbox against the deployed `0.1.0+544bd87f…`. The host refused it on the first absent
  identity dimension (`refused: GameBuild (7.0.1 vs );` once per retry from 23:33:10) and it never entered the world,
  while the host and Guest A did; the CUO-build dimension itself read `refused: CuoBuild (0.1.0+544bd87f… vs
  0.0.0-crafted)` with the same line rendered on the guest's own status line in Chinese.
- Priority: High
- Category: Remote medical / medical operation session / real-time syringe
- Parent: `remote-medical-native-minigame-parity.md`
- Source: User confirmation (2026-09-06) — real-time injection is required; breaking changes are allowed and old compatibility must not be preserved.
- Selfcheck: `docs/evidence/selfchecks/players/remote-medical-operation-session-realtime-injection-selfcheck.md`

## Objective

Build the reusable **MedicalOperationSession** protocol and migrate injectable/IV medicine from the current completion-time single-dose report to a real-time incremental injection stream.

The new session layer is the foundation for later stages (shrapnel, amputation, AED/defib, etc.), so it must be generic enough to carry per-minigame update payloads.

## Current state

- `RemoteMedicalOperationHandler` starts the native `SyringeMinigame` on the display body, accumulates delivered ml, and sends one `PlayerItemUseRequestMsg.DoseAmount` when `MinigameBase.EndMinigame` fires.
- The host applies the full delivered dose once, after the minigame already ended.
- The target does not see body changes while injection is in progress.
- There is no operation id, no resource lease, no intermediate progress, no robust partial/disconnect semantics.
- Old compatibility is intentionally not a constraint: the project is unreleased and the version check strategy will be strict after release.

## Design

### Logical operation

A logical medical operation is modelled as:

```text
Start -> Active (updates) -> End/Cancel
```

The terminal `End` is the single authoritative commit. Intermediate updates are authority-aware state deltas, not independent final commits.

### Host side

- Host keeps a `MedicalOperationRegistry`.
- Each session has:
  - `OperationId`
  - operator SteamId
  - target SteamId
  - limb index (where applicable)
  - item instance id (where applicable)
  - operation kind
  - sequence / version
  - resource reservations:
    - item reservation: only one operation may consume the same item instance at a time
    - optional limb reservation for operations that must not interleave on the same limb
  - state: `Pending`, `Active`, `Committed`, `Cancelled`, `TimedOut`
- Host validates start/update/end with accept-first arbitration: the first plausible report is accepted, obvious conflicts are corrected, and a correction never blocks the player.

### Wire messages

New dedicated messages (names are provisional):

- `MedicalOperationStartRequest` — operator → host
- `MedicalOperationStartAck` — host → operator
- `MedicalOperationUpdate` — operator → host, typed per operation kind
- `MedicalOperationState` — host → target/observers, authoritative progress
- `MedicalOperationEndCommitted` — host → relevant players, final terminal state
- `MedicalOperationCancel` / `MedicalOperationTimeout` — host or client teardown

For injection, the update payload carries the newly injected ml since the last report.

### Injection cadence

- The operator runs the native `SyringeMinigame` locally for input/feel.
- The operator sends the ml delivered since the last report on every native minigame frame that actually delivers more liquid (per-frame report); the host applies each accepted delta and broadcasts authoritative progress in the same frame. A future global adaptive-flow-control item may lower this cadence dynamically under bandwidth pressure (see `global-adaptive-report-rate-flow-control.md`).
- The host applies each accepted delta to the authoritative character snapshot and broadcasts progress.
- The item is reserved at start and drained in the same increments. The final end message carries the exact terminal item/health/limb state.

### Cancel / disconnect / partial

- Already-committed ml remains committed.
- Unreported ml is not applied.
- The item drain matches only the committed ml.
- On disconnect or timeout the host releases the item and any limb reservation, then terminates the session with a terminal result that reflects committed progress only.

### Compatibility / cleanup

- The old completion-time-only syringe pathway is removed or replaced. Any now-unused `DoseAmount`-only shortcut is deleted rather than kept as dead compatibility.
- Protocol version is bumped; mixed versions are explicitly rejected by the future strict version gate.

## Acceptance matrix

### Roles / directions / views

| # | Scenario | Expected |
|---|---|---|
| 1 | Guest injects host (guest → host) | Host-side target/body effects progress during the minigame, not only after End; host operator receives authoritative item-drain updates |
| 2 | Host injects guest (host → guest) | Guest target sees progressive body/health/limb changes while the host's native minigame is running; host operator sees its own item drain |
| 3 | Guest injects guest via host relay | Both participants and the host receive the same committed progress stream; the host applies each delta to its authoritative snapshots |
| 4 | Operator view | The acting player's local injected item condition/liquid stacks track the committed ml progressively; no one-shot full drain at End |
| 5 | Target view | The target's own body (if that player is a participant) and the remote WoundView display body both advance with each committed ml |
| 6 | Third-party observer view | A player who opens the remote medical view mid-injection sees the same committed progress as participants, without being able to mutate it |

### Terminal / cancellation / robustness

| # | Scenario | Expected |
|---|---|---|
| 7 | Operator cancels mid-injection | Already-committed ml remains applied and item drain matches committed ml only; no uncommitted ml is applied; item and limb reservations are released; one terminal EndCommitted(Cancelled) is sent |
| 8 | Operator disconnects mid-injection | Host commits all already-reported ml, releases reservations, and terminates the session with EndCommitted(Disconnected); no further updates are accepted |
| 9 | Session times out (no update within configured idle window) | Host commits already-reported ml, releases reservations, and sends EndCommitted(TimedOut) |
| 10 | Target disconnects mid-injection | Session is torn down with committed ml preserved, reservations released, and no target-application is attempted on a missing snapshot |

### Concurrency / arbitration

| # | Scenario | Expected |
|---|---|---|
| 11 | Two operations attempt to use the same item instance simultaneously | Second Start is rejected (item reservation) while the first session is active; no item can be consumed by two sessions |
| 12 | Two operations attempt to mutate the same target + limb simultaneously | Both may start: the 2026-09-19 ruling (`concurrent-medical-operations`) deleted the target/limb lock; injection is repeatable, so each completed operation applies, and a unique unit resolves once with the loser answered `AlreadyHandled` |
| 13 | Two injectable operations on different limbs/items of the same target | Allowed; each session keeps its own reservations and progress identity |
| 14 | Operator already has an active medical operation | Second Start is rejected; one operator cannot run overlapping native minigame sessions |

Row 12's expectation was superseded by the 2026-09-19 ruling recorded in
`concurrent-medical-operations.md` (point 1 and "Ruling 2026-09-19"): the limb lock is
deleted, what does not coexist is a UNIQUE unit's resolution. Corrected here on
2026-10-19, before batch `20261023-b` judged the table.

### Protocol / commit semantics

| # | Scenario | Expected |
|---|---|---|
| 15 | Intermediate update arrives | Host applies only the accepted delta to the authoritative item/target snapshots; no final/terminal event is emitted for an update |
| 16 | End arrives | Exact delivered-total ml is reconciled; any remaining unreported delta is committed once; exactly one EndCommitted is emitted as the sole terminal result |
| 17 | Update repeatedly exceeds remaining item liquid | Host clamps to the available liquid; no negative item amount and no negative target health value |
| 18 | Mixed liquid medicine | Each incremental draw remains proportional across all stacks; the final committed ml equals the sum of all accepted deltas capped by the original total |
| 19 | Old completion-time single-dose request for injectable medicine | Removed / no longer reachable from the remote medical path; direct generic use of injectable items is refused so real-time session remains the only injection route |
| 20 | Mixed CUO versions | Strict handshake rejection after protocol-version bump; no old/new compatibility shim is provided |

### Observable / lifecycle

| # | Scenario | Expected |
|---|---|---|
| 21 | Session registry after End | The active session is removed and reservations are released; a new operation can start on the same item/limb |
| 22 | Host session ends / lobby closes | All in-flight sessions are cleared; no stale session can send or block later interactions |
| 23 | Operator closes remote medical view mid-injection | Cancel is sent/processed; the native minigame is torn down; committed progress remains; uncommitted input is discarded |

### Timed-only medicine note

For medicines whose only effect is a timed native `DoTimedOp` (stimulants,
procoagulant, epinephrine, etc.), intermediate updates intentionally do not start
the timed effect on the target body. The single `EndCommitted` carries the
committed timed effect once, so no overlapping/stacked native cooldowns are
created. The real-time guarantee for those items is the committed item drain and
minigame progress; the timed body effect begins at the sole authoritative
terminal.

## Red-test plan (to be executed before implementation)

The focused regression test must fail on the current code and prove that injection is not progressive, e.g.:

- Host service receives an `Update`/incremental dose event and target state does not change until `End`.
- Or a unit-level probe asserts that a mid-operation commit path exists and currently throws/returns false.
- The test must be a real runtime failure on the current implementation, not a compile failure.

## Out of scope for Stage 1

- Shrapnel multiplayer session (Stage 2).
- Bandage, dislocation, AED, manual defib, amputation (Stage 3).
- CPR (future).

## Row 20 — the version gate, read without an old build (2026-11-06, batch 20261106-o)

Row 20 asks for "strict handshake rejection after protocol-version bump; no old/new compatibility shim is provided".
The protocol number is frozen at `1` since `c2eaa962` (pre-release: no wire change moves it), so an old client would
announce a retired number — `c2eaa962^` declared `public const int Current = 45;`.

Instead of building that old tree, `tools/acceptance/driver/eval-declarations/version-mismatch.cs` assembles the exact
`HandshakeMsg` an old client sends (`Protocol = 45`, empty `SceneStateMsg`) and hands it to the live session's own
`PacketSender`, addressed to the host. Declared on the guest as `eval-41`; the recipe answered
`sent:45:true:host=host`. The host log then read:

```
[2026-11-06 22:55:20.486] [WRN] [CasualtiesUnknownOnline.Runtime.Session.Handlers.HandshakeHandler] Peer guest speaks protocol 45; we speak 1. Rejecting.
```

The handler returns before touching any state: no ack, no world join, no shim (the only protocol branch is the equality
check). Both clients were re-read after the rejection and still showed `inWorld=true`, the same lobby and
`gateWaiting=false` — a rejected handshake from an already-connected peer does not disturb the running session.

Limits: the frame travels over the guest's established transport, not a fresh connection, so this proves the gate where
it lives (the handshake body) rather than a transport-level refusal at connection setup; and only the host side of the
check was driven, though the guest-side mirror `HandshakeAckHandler` carries the same equality test.

## Verification by build

- **2026-10-23, build `d960f05f8`**. Checks included `MedicalOperationSessionServiceTests`. Cases — 19 passed, 4 unverified. Session op 7: alt local opiate 12.487/24.909/37.291, host saved copy 12.459/24.882/37.303, operator display 12.459/24.882/37.245; terminal 9.00.
  - Unverified — Operator disconnects mid-injection: host commits reported ml, releases reservations, EndCommitted(Disconnected). Not staged: the guest-quit step was skipped when the re-lobby step failed; the suite's `OperatorDisconnect_MidInjection_KeepsCommittedAndReleases` passed in this batch.
  - Unverified — Target disconnects mid-injection: committed ml preserved, reservations released, no application on a missing snapshot. Not staged: the alt quit happened with no active session (the host had already left the lobby, `localInWorld:false`); the suite's disconnect case passed.
  - Unverified — Mixed CUO versions: strict handshake rejection. No old-version artifact exists on this machine to launch; the compare is in `HandshakeHandler`/`HandshakeAckHandler` (`protocol != ProtocolVersion.Current`), not re-run live.
  - Unverified — Host session ends/lobby closes: in-flight sessions cleared, no stale block. `home.leave` ended the session (`Session ended (role Host kept)`), host state `active=false`, registry 0 and claims empty (`x10-A-*`), but no session was active at the moment of the leave (the release's start had not opened), so "in-flight sessions cleared" is not proven; the re-lobby/continue step answered `lobby=missing`.
- **2026-10-24, build `9c350df3`**. Injection checks passed for rows 8, 10 and 22, including the host leaving during a live operation after 2.00 ml. The older installation was unavailable in this session.
- **2026-11-06, build `e0727f8f`**. A member sent a handshake declaring protocol 45. The host refused it at the version gate and the existing session survived. This checked the message handler after connection.
- **2026-11-07, build `544bd87fd`**. An actual client built from 3005409c was refused by the newer host for a CUO build mismatch. The matching pair remained connected.
