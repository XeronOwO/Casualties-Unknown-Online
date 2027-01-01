# Bleeding reconciliation

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Log review

## Design

Keep the displayed wound, actual blood loss and saved state consistent
when the body owner and the host process different updates.

See [`docs/design/mechanics/medical-view.md`](../../design/mechanics/medical-view.md).

## Run sheet

- [ ] On the host, five comparisons exceeded the bleeding tolerance while
  the model was advancing. Three differed by 0.08 to 0.09 in total speed.
  Two consecutive reports diverged by 36.85 and 61.65 on one limb.
  The comparison runs before the host preserves continuous vitals.
- [ ] Correlate fresh injury, natural recovery, treatment, scripted
  health changes and delayed reports with the owner's actual wound,
  the host simulation, remote view and subsequent save. Determine which
  discrepancies converge and whether any real treatment or injury is
  lost. A comparison alone does not establish a failed bandage.
- [ ] Exercise both roles and delayed updates. Compare blood loss over
  time as well as the instant limb value, and check a reconnect. Keep
  meaningful divergence visible in diagnostics.
