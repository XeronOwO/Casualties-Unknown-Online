# Carried rows must follow the active character inventory

- Status: In progress
- Priority: High
- Source: 2026-12-20 host Info log; a live custody projection found one carried row with no local object for about 19 minutes.
- Related: `done/carried-inventory-registration-re-report.md`, `done/restore-leaves-stale-carried-rows.md`, `done/item-custody-single-authority.md`

## Evidence

During a host layer advance on 2026-12-20, the member briefly reported `InMenu` and then `InWorld` while following the next layer. The host sent the member's saved character with four carried items. The next character snapshot omitted a water bottle and reported that it left the inventory without an item-custody event; the member's carried-inventory report contained three items. The kernel still said the member carried the water bottle, while the host had no corresponding object. The custody projection then emitted the same warning once per second for about 19 minutes. At the later menu-return cut, the stale kernel row was added back into the saved character at slot 5.

This narrows the trigger to the layer-transition hand-over, but the host log alone does not establish whether the bottle was consumed, dropped, or lost while the member's body/inventory was being replaced, nor whether the first three-item snapshot raced the restore. Do not treat the snapshot difference alone as proof that the item should be terminal: trace the native transition and the missing event path first. A complete carried-inventory report is repeated during registration, so removing every absent row on every report would conflict with the existing registration-only rule and can race ordinary item operations.

The boundary evidence is now explicit in the protocol: the first complete carried-set report after an entry/restore window carries `isBoundary`. Only that report can retire carried/contained rows for the same owner that are absent from its recursive set. Ordinary 5-second and 60-second repeats remain registration-only.

While testing that boundary, a nested-container reproduction exposed an ordering defect: destroying a missing parent first is rejected while its contained rows are live; the loop later retires descendants but never retries the parent, leaving stale rows behind. Reconciliation now resolves ownership and depth from one pre-mutation snapshot and retires deepest descendants first. `MissingContainer_RetiresItsEntireTreeBeforeLosingTheOwner` covers this code-level cause; it does not establish whether the 2026-12-20 water-bottle loss followed the same path.

## Work

1. Trace the layer-transition hand-over and player-body replacement boundary through native inventory capture, item operation reports, character snapshots, and kernel custody rows.
2. Reproduce a member following a layer transition with the same character, then leaving/re-entering with that character and with a newly selected character; compare item ids on both clients and distinguish pre-restore snapshots from settled snapshots.
3. Reconcile a row only at a boundary that proves the old character inventory is no longer authoritative; preserve carried rows for a returning saved character.
4. Add focused tests for both returning-character preservation and stale-row retirement, then verify the custody projection converges to zero mismatches in a two-client run.

The stale-row retirement half is implemented and covered by `CarriedInventoryBoundaryTests`; live two-client convergence still needs a post-deploy run.

## Exit

An item that leaves a live character inventory has one explicit, authoritative outcome (world, terminal, or a different owner). Repeated registration reports cannot resurrect or prematurely retire it, and re-entry leaves no stale carried rows or missing objects.
