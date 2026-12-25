# Comprehensive medical UI / medical-item minigame gap audit (fentanyl is a surface symptom)

- Status: Done — accepted by batch `20261023-b` on the deployed artifact (`0.1.0+d960f05f…`): the
  native syringe minigame runs and drains incrementally, the host's happiness rises with the committed
  dose on the guest's panel, the panel ECG reads the display body and stops with the host's heart, the
  bottom icons equal the host's own set, the sleep control is hidden, and all directions (guest→host,
  host→guest, guest→guest, third-party) were observed.
  Two panel findings the user raised during that run are their own `todo/` tickets (identity header,
  heartbeat alarm).
- Priority: Critical
- Acceptance (20261005-c): the batch named this ticket, and its session closed on the sibling
  `remote-inventory-native-parity-rework` rows; the syringe-drag-on-a-remote-limb staging this ticket's
  rows need was not built, so every row here stays unjudged and the ticket stays in `review/`.
- Category: Remote medical / cross-player medicine
- Source: User report (2026-09-06) — a guest used fentanyl on the host through the remote medical panel. The guest saw the whole syringe drain instantly with no native injection minigame; the host's medical panel did not show the fentanyl happiness change, heart rate displayed 0 while the waveform still animated, and the remote medical panel leaked the viewer's own bottom status icons and left the sleep button enabled.
- Landed: 2026-09-06 — native syringe minigame routing for cross-player injectable/IV medicines, partial-dose wire, remote WoundView display projection, ECG/Moodle redirection and sleep-button disable all implemented; full gates green; latest DLLs deployed and artifact-verified; awaiting final user dual-client acceptance.

## Acceptance findings (2026-09-06, resolved in follow-up)

The user opened this review ticket for acceptance and found the following
issues. They are recorded in
`docs/backlog/done/remote-medical-panel-acceptance-issues.md` and were
resolved by the display-projection follow-up (see that ticket plus
`docs/evidence/selfchecks/players/remote-medical-panel-acceptance-projection-selfcheck.md`).
This parent ticket remains in review for the final unified acceptance pass.

1. Guest injects fentanyl into the host; the guest sees the host's mood/happiness update only at 1 Hz, not the rapid post-fentanyl rise.
2. When the host stops breathing, the guest sees Insufficient ventilation on the host's medical panel. The icon should indicate apnea. The other icons update correctly.
3. The guest sees the host's medical panel ECG that is still the guest's own, not the host's; after the host's heart stops, the ECG still beats normally.

## Problem

The current remote medical treatment path supports injectable/IV medicines through `PlayerItemUseRequest` → `RemoteMedicineCatalog` / `RemoteMedicineApplication`. That path was host-authoritative and pure-snapshot based: it applied the curated per-ml effects to a character snapshot and drained the item, but it did not reproduce the native `SyringeMinigame` flow that local fentanyl injection uses (`Item.cs:1035-1057`, `WaterContainerItem.Inject`).

The remote medical view itself is implemented as a native WoundView pointed at a display-only body copy (`RemoteMedicalCoordinator`). The display copy lacked the inactive-body derivations (opiate/antidepressant happiness, mindwipe, blood-pressure readout) and the native HUD pieces still read the viewer's own body.

## Landed changes

- **Native remote syringe minigame**: injectable/IV medicines dragged onto a remote limb now start the native `SyringeMinigame` against the display body. `RemoteMedicalOperationHandler` accumulates the actually delivered ml, keeps the syringe fill in sync via a temporary item condition projection, and on `MinigameBase.EndMinigame` sends `PlayerItemUseRequest` with the exact ml. The session is cancelled on remote-focus close; `StartMinigame` success is verified before the session is kept.
- **Partial-dose protocol**: `PlayerItemUseRequestMsg.DoseAmount` (proto field 4) carries the minigame-delivered ml; `0` keeps the previous full per-item dose. `RemoteMedicineCatalog` and `PlayerItemUseService` honor the explicit amount, capping by remaining liquid and drawing proportionally across liquid stacks. `ProtocolVersion.Current` bumped 10 → 11.
- **Remote display fidelity**: the inactive display body's heart rate, blood pressure readout, opiate happiness, antidepressant happiness and mindwipe are projected; stale mindwipe components are removed when no longer present. This path has since been absorbed into `RemoteCharacterDisplayProjection` by the unified remote display projection rework.
- **Native HUD redirection**: while the remote WoundView is open, the ECG inside the WoundView reads the display body, `MoodleManager` reads the display body for the bottom status icons, and the nap button is visibly disabled (TakeANap remains blocked).
- **Selfcheck**: `docs/evidence/selfchecks/players/remote-medical-fidelity-and-syringe-minigame-selfcheck.md`.

## Acceptance criteria

- Guest using fentanyl on the host follows the normal injection interaction instead of an instant full drain.
- After the injection completes, the guest viewing the host's medical panel sees the host's happiness rise to the expected post-fentanyl value.
- The remote medical panel shows a non-zero host heart rate consistent with the host's actual body, while the ECG waveform follows the same display body.
- While viewing another player: bottom status icons show the viewed player's stats, not the viewer's own.
- While viewing another player: the sleep button is disabled/blocked; no nap can start from the remote focus.
- All roles/directions are covered: guest→host, host→guest, and third-party views.
- Full build, tests, architecture/event/entity gates pass before review; latest DLLs deployed and artifact-verified before user acceptance.

## Non-goals / open questions

- No parallel CUO medical panel; native WoundView remains the only medical UI surface.
- The exact remote minigame interaction model chosen here is "run the native minigame on the acting client and report only the delivered ml"; target-client and no-minigame alternatives are not implemented.
- Host-side anti-cheat validation of `DoseAmount` remains a future strict-validation item; accept-first arbitration semantics are unchanged.

## Verification by build

- **2026-10-23, build `d960f05f8`**. Cases — 7 passed. The remote release started the native `SyringeMinigame` (`syringe-drive` read `minigame=SyringeMinigame`), and the item drained in accepted 5 ml increments (condition 0.8506/0.8006/0.7506/0.7006) with one terminal. Op 4: host local opiate 73.8→115.0, opiateHappiness 52.4→94.6; operator display 73.9→115.1 and 49.0→92.2, moodles `overdose2/happy6` → `overdose3/happy7` (`i7-*`). The panel's own rows are judged in the sibling record row 1.
  - Passed — The remote panel shows a non-zero host heart rate and its ECG follows the same display body.
  - Passed — While viewing another player, the bottom status icons show the viewed player's stats. While the remote focus was open the native nap control was not presented at all (`napVisible=false`, `napInteractable=false`). The workout list hidden and the HUD hand-swap graphic disabled (`workoutVisible=false`, `handSwapEnabled=false`). Guest→host op 4 (`i7-*`), host→guest op 6 (`i9-*`), guest→guest relay op 7 (`i10-*`), bystander view op 5 (`i8-*`) — each with the same committed-progress and terminal shape. The batch's focused medical-session suite ran green (9/9). The ticket's landing cycle recorded the full-suite/gates evidence. This run proves the deployed artifact is the tree's build.
