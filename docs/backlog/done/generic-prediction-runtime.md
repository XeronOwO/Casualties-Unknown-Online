# Prediction and reconciliation

- Status: Done
- Priority: Medium
- Category: Architecture

## Design

`docs/design/model/item-custody.md` defines the identity and owner that a pending action must preserve.

Native input and local movement stay on the owner. `SessionStatePump` interpolates the remote view.
`RemoteDragIntentDispatcher` sends intents to an owner whose outcome settles placement. A gesture
does not predict a change to another player's body. Ordinary item reports use the kernel verdict.

`GuestCommandReconciliation` indexes the ordered per-item queues by operation ID. Refusals match
operation, item and kind. Earlier input cannot reclaim rollback ownership after a newer action.
Discrete actions retain the original frame, but a native use only needs its verdict token. Entering
another run, descending and ending the session retire the applicable requests. Pickup coordinates
belong to the live item marker and disappear with its identity.

## Verification

`GuestCommandReconciliationTests` sends 4,095 use reports after one spawn, leaving two records.
Another 4,096 pickup reports retain eight records including creation. It covers delayed creation and
carried registration across descent, reversed judgments, teardown, duplicate commits, lost replies
and an observing third member. `ItemRaceTests` compares the host table and every verdict with the
delivery order. A refused request can close without another native rollback.
