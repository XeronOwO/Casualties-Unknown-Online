# Validate member reports against authoritative facts

- Status: Todo
- Priority: Medium
- Category: Session / consistency

## Design

`docs/design/model/authority-and-judgement.md` assigns each report to the side that can observe it.

Keep the [existing checks](../done/validation-and-source-checks.md) for sender, command authority,
ownership, native drop tables and `ItemInfo.usable`. Use the [report inventory](../../architecture/member-report-validation.md)
to distinguish shared facts from observations that only a player can make.

Check state transitions during handover, late reports, duplicate operations and reconnect. Validate
only facts the host can establish from the active world and item ledger. Preserve native refills,
repairs, mod-defined effects and the patient's own judgment. Include valid and refused operations in
tests and verify that a refusal resolves pending state without overwriting a newer change.
