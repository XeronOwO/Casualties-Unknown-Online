# Prediction and reconciliation

- Status: Todo
- Priority: Medium
- Category: Architecture

## Design

`docs/design/model/item-custody.md` defines the identity and owner that a pending action must preserve.

Inventory the current pickup, drag and movement paths. Share operation tracking where the same
authoritative result confirms or rejects a predicted action. Keep the player's own movement and
native input responsive. Only restore state still owned by the rejected operation.

Cover acceptance, refusal, duplicates, reordered results, superseding input and teardown.
Check that a previous run cannot restore an item into a new one. Measure the pending count under
repeated use and compare the local and remote views during delayed delivery.
