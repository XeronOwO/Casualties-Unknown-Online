# Remote medical panel acceptance issues (mood cadence / breathing icon / ECG)

- Status: Done — all four rows pass in batch `20261023-b` on the deployed artifact
  (`0.1.0+d960f05f…`): the fentanyl mood ramp advances with the committed dose (not at 1 Hz), the
  breathing-stop icon is `cantbreathe3` on the host's panel and the guest's display, the panel ECG reads
  the display body and stops at heart rate 0, and the other bottom icons equal the host's own set.
- Priority: High
- Acceptance (20261005-c): the batch named this ticket, and its session closed on the sibling
  `remote-inventory-native-parity-rework` rows; the syringe-drag-on-a-remote-limb staging this ticket's
  rows need was not built, so every row here stays unjudged and the ticket stays in `review/`.
- Category: Remote medical / WoundView display / real-time injection
- Parents:
  - `docs/backlog/done/remote-fentanyl-injection-and-medical-panel-desync.md`
  - `docs/backlog/done/remote-player-medical-panel.md`
  - `docs/backlog/review/remote-medical-stage-1-injection-session.md`
- Source: User acceptance findings (2026-09-06).

## Landed (2026-09-06 follow-up)

The three reported display issues were fixed at the display-body projection root
rather than as isolated patches:

- **Mood cadence**: the inactive display body now carries a raw opiate actual
  and runs the native `Painkillers` 5-units/sec ramp toward the committed
  `OpiateAmount - OpiateTolerance` every frame, so the remote medical view
  follows the owner's curve at the committed-dose cadence instead of waiting
  for the 1 Hz snapshot.
- **Breathing icon**: `Body.breathing` is projected from
  `Alive && RespiratoryRate > 10` (native `Body.cs:2770`), so a stopped remote
  breath produces the critical `cantbreathe` moodle instead of the generic
  `hypoventilation` one.
- **ECG**: `ECGVisualizer.get_body` redirect is now a Harmony Postfix (the old
  Prefix was overwritten by the native getter), excluding only the viewer's own
  consciousness ECG. The display body's `heartProg` is advanced every frame so
  the redirected waveform animates and stops at `heartRate <= 0`.

Selfcheck:
`docs/evidence/selfchecks/players/remote-medical-panel-acceptance-projection-selfcheck.md`.

- [ ] Awaiting final unified acceptance.

## Reported issues

1. **Fentanyl mood update rate is 1 Hz**
   - Guest opens the host's medical panel and injects fentanyl into the host.
   - The guest only sees the host's mood/happiness update at the 1 Hz character
     snapshot cadence, once per second.
   - The rapid mood increase after fentanyl is not reflected in real time.
   - Expected: the remote medical view should show the authoritative mood
     progression while the injection is active / shortly after, not only at 1 Hz.

2. **Breathing-stop icon is wrong on the remote medical panel**
   - The host's breathing stops.
   - The guest sees Insufficient ventilation at the bottom of the host's medical panel.
   - Other bottom icons sync normally.
   - Show the host's apnea icon as soon as the host stops breathing. The viewer's
     own condition must have no effect on the icon.

3. **ECG on the remote medical panel is still the viewer's own**
   - The guest opens the host's medical panel.
   - The ECG waveform shown is still the guest's own ECG, not the host's.
   - After the host's heart stops, the ECG still continues beating normally.
   - Expected: while viewing a remote player, the ECG must read the remote
     display body / host heart state, and must stop/change when the host's
     heart stops.

## Acceptance matrix placeholder

| Scenario | Expected | Current observed |
|---|---|---|
| Guest injects fentanyl into host; guest watches host mood | mood rises promptly with the committed dose | mood updates at 1 Hz |
| Host stops breathing while the guest watches the host's medical panel | Host's apnea icon | Insufficient ventilation |
| Host heart stops; guest watches host medical panel | ECG stops / reflects host heart state | ECG is guest's own and keeps beating |
| Other bottom icons | sync with host | currently sync normally (isolated issue) |

## Non-goals / known boundaries

- No parallel CUO medical panel; the native WoundView remains the only medical
  UI surface.
- Deepest negative opiate clamp and `randomFibrillationVariation` /
  `defibShockedFrames` ECG presentation remain approximate/not carried in the
  display projection; they are outside the three reported acceptance issues.

## Verification by build

- **2026-10-23, build `d960f05f8`**. Cases — 4 passed. Guest injects fentanyl into the host; while viewing, the host's mood rises promptly with the committed dose, not at 1 Hz. Sessions op 4/5/6 applied fentanyl natively. Host forced to `respiratoryRate=0` (the game derives `breathing=false`). Guest display read `breathing=false, respiratoryRate=2.938`, moodles `[cantbreathe3,hunger0,hot0,wet1]`, the host's own panel the same `cantbreathe3`. Host forced to `heartRate=0`; guest display `heartRate=0`, `heartProg` identical over 2 s (delta 0), moodles `cardiacarrest3`; the panel's ECG visualizer answers the display body (`ecgDisplay=1`, the consciousness overlay stays local `ecgLocal=1`); frame shows the flat waveform and the red 0 heart readout. Restored to the measured 76.5 and the display converged. Paired state: host `sicknessAmount=20` → guest display moodles exactly `[confused2,hunger0,thirst0,sick0,hot0,wet0]`, the host's own panel the same set; frame shows the sick icon; after `sickness=0` it is gone from the display. The fentanyl state repeated the equality for `hypotension/hypoventilation/overdose/happy` on both clients.
