# Chip surgery

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Case 47

## Design

Keep patient controls available and synchronize the operating pose.

See [`docs/design/mechanics/medical-view.md`](../../design/mechanics/medical-view.md).

## Run sheet

- [ ] Allow the patient to open the medical panel with its binding and use the backpack during chip surgery. Prevent mounting another player from bypassing the operation, including stale menu actions and remote requests.

- [ ] Repeat the operation. Both peers should see the patient lying on the table throughout, including the second attempt. Check cancellation, completion, interruption and restored controls.
