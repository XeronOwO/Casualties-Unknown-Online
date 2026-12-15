# Validate member reports against authoritative facts

- Status: Done
- Priority: Medium
- Category: Session / consistency

## Design

`docs/design/model/authority-and-judgement.md` assigns each report to the side that can observe it.

Keep the [existing checks](../done/validation-and-source-checks.md) for sender, command authority,
ownership, native drop tables and `ItemInfo.usable`. Use the [report inventory](../../architecture/member-report-validation.md)
to distinguish shared facts from observations that only a player can make.

The host resolves source and destination through the outermost container. Carried registration
admits new identities for the reporting member and projects the committed tree to observers.
Refused creations stay absent from ground reports, carried roots and child rows. The report's
run and layer must match the current baseline. Native quantities, modifications, local minigames
and the patient's experience remain with the player who can observe them.

## Verification

`GameStateItemDefectFamilyTests` checks a handover with stale owner fields at two depths.
`CreationBeforeOperationTests` mixes valid, refused and foreign items and checks the projected
contents. `CommandAdmissionIntegrationTests` separates the wire verdict from pickup rollback.
`GuestCommandReconciliationTests` covers delayed, repeated and superseded operations. A host
commit is published once, and a retry receives the original answer only on the requesting peer.
