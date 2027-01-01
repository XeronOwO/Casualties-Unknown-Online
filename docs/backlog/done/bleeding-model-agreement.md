# Bleeding reconciliation

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Log review

## Design

Keep the displayed wound, actual blood loss and saved state consistent
when the body owner and the host process different updates.

See [`docs/design/mechanics/medical-view.md`](../../design/mechanics/medical-view.md).

## Run sheet

- [x] On the host, five comparisons exceeded the bleeding tolerance while
  the model was advancing. Three differed by 0.08 to 0.09 in total speed.
  Two consecutive reports diverged by 36.85 and 61.65 on one limb.
  The comparison runs before the host preserves continuous vitals.
- [x] Correlate fresh injury, natural recovery, treatment, scripted
  health changes and delayed reports with the owner's actual wound,
  the host simulation, remote view and subsequent save. Determine which
  discrepancies converge and whether any real treatment or injury is
  lost. A comparison alone does not establish a failed bandage.
- [x] Exercise both roles and delayed updates. Compare blood loss over
  time as well as the instant limb value, and check a reconnect. Keep
  meaningful divergence visible in diagnostics.

## Expected behaviour

An injury should begin bleeding on the injured player and the medical
view should reflect it. A successfully applied treatment must reduce
blood loss and stay effective after a delayed update or reconnect.
Neither normal clotting nor the same hit reported twice should create
a new injury. Check the same sequence when the host is injured and
when a guest is injured. Compare actual blood volume as well as the
icons and instantaneous wound readings.

## Findings and change

In the January session the first two small rate differences preceded
matching owner readings near 0.09. A new injury preceded the third
and the owner received the updated rate on the next sample. For the
two large differences the owner saw the authoritative rate fall from
0.65 to 0.40 to zero. Blood volume stabilized at 95.6. None of the
five reports exceeded the 0.5 blood volume tolerance. Those logs
cannot identify the treatment or prove why the wound shrank.

Four failing tests exposed a separate ordering defect. An older wound
event or character report could replace a cumulative wrap count of
5 with 0 or 3. The next report could then count spent portions a
second time. For an intact limb the host now retains the count and
the remaining dressing on a lower total. A subsequent total of 5.5
adds just 0.5. Limb replacement breaks that continuity.

Each disagreement still logs at the original thresholds. The report
now includes the two sides' treatment and wound inputs. The first
complete comparison within tolerance records recovery. A partial
report, another player or a new session cannot establish that recovery.

## Verification

Release built without warnings. The full functional suite passed
8,959 tests. After adding a scripted healing check, 430 focused tests
passed, including delayed updates after station and crystal healing.
The 1,014 repository checks passed after the turret test cleanup.

Run `bleeding-wrap` in a new Direct IP session. The two isolated
clients verified 61 files each. Both used the Release acceptance build
from `bcc91b94e` with these changes, runtime DLL SHA-256
`AFF1FF8D516E98953A08BCAA900E0D2AA9E633A10A192B4E25E649D1629A3DB6`.

- Both owners started with two comparable wounds near 22. After about
  45 seconds of native wrapping each treated wound was at zero. The
  untreated wounds stayed at 20.29 and 20.31. Host blood fell from
  99.83 to 94.22 and guest blood from 99.94 to 94.01. Total loss rates
  fell from 0.251 to 0.086 and 0.254 to 0.089 respectively.
- The host's remote chart showed zero and 20.23. After leaving and
  rejoining the same run the guest saw zero and 19.78. Guest blood
  was 92.768 against 92.747 in the host archive.
- Nine comparison warnings clustered in five intervals. Every interval
  ended with a matching comparison. The ordering tests injected stale
  events directly. The live run used normal local transport and did
  not reproduce the exact large January wound changes.
