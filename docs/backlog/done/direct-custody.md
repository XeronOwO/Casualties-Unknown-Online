# Carried rows must follow the active character inventory

- Status: Done — boundary retirement, different-character Continue, and nested
  carried-tree restoration are implemented and verified.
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

The stale-row retirement half is implemented and covered by `CarriedInventoryBoundaryTests`.

## 2026-12-22 full-set boundary acceptance

The clean deployed pair checked the guest's complete four-item inventory on
both clients at 12 points: before transition, after transitions into layers 2
and 3, after member re-entry on layers 2 and 3, and after native transitions
into layers 4 through 10. Every local ID set exactly matched the host's root
custody set, all root rows named the guest as owner, and the marked water
bottle ID `18664923935` remained unchanged. The same selected character
returned after the two tested member re-entries. This run did not cover a new
character, Continue, or nested contents. The enclosing `layer-arrival` case
later failed its separate layer-10 clearance assertion. See the
[the recorded checks](#verification-by-build).

The same-character layer re-entry row is covered on the tested path. Keep this
ticket open for different-character re-entry and the Continue boundary, then
confirm that stale rows still retire only after a complete boundary report.

## 2026-12-22 post-deploy reading

Build `0.1.0+86d13049bd28de4fd8abbd98ee38aaff992ce5dd` on game build `27388784`; isolated owned pair.

- `layer-arrival` passed in 164.8 s. During the layer hand-over, the guest briefly reported four `ObjectWithoutRow` objects and the host briefly reported the same four guest-owned items as `RowWithoutObject`; the following settled sample on each client reported `mismatches=0`. The comparator excludes absent owners and representations not materialized on that client, so row and object totals need not match. Both clients finished the case without errors (1,031 host and 1,286 member warnings).
- `save-continue-reentry` passed in 95.8 s. The same member marker ID `26217785870` was present in both restored character snapshots and the member body after each rejoin. At each entry, the host kernel still assigned that ID to the member. The member's projection had transient one- and two-object differences during materialization, then reported `mismatches=0`; the case had zero errors on both clients (7/3 warnings).
- In the same suite, `host-after-continue` failed while waiting for the next run's first-time member to confirm the native character picker. A later isolated run passed after the fixture drove the picker. That case concerns session entry, and its result is recorded with the host-after-continue ticket.

The pair now has a clean settled custody projection after the tested layer hand-over and repeated Continue, with one saved item ID preserved under the returning member. The run did not compare the full carried set through every layer edge or cover a leave/re-entry where the member selected a different character. Keep this ticket in progress until both ownership outcomes are read on both clients.

## Exit

An item that leaves a live character inventory has one explicit, authoritative outcome (world, terminal, or a different owner). Repeated registration reports cannot resurrect or prematurely retire it, and re-entry leaves no stale carried rows or missing objects.

## 2026-12-23 current-build Continue re-entry

Build `0.1.0+33e6490edf837a7850c254ac865cd328780b93ee` on game build
`27388784`; isolated owned IP-direct pair.

- `save-continue-reentry` passed in 43.0 seconds with zero case errors on
  either client. The native Continue path was exercised twice.
- The guest's complete four-item bag matched on both clients after each
  restore. The marked guest lantern `12019637311` remained in the bag and the
  host kernel continued to assign it to the guest after both rejoins.
- The saved enemy survivor and native world facts replayed on both clients.

This closes the current-build Continue boundary for the same selected
character. Different-character re-entry and nested carried contents remain
open, so the ticket stays In progress.

## 2026-12-24 different-character Continue acceptance

Build `0.1.0+c652c3b5d035326393eb5816398255cae8fdb64b` on game build
`27388784`; isolated owned IP-direct pair.

- `character-continue` passed in 64.8 seconds with zero case errors. Before
  leaving, both clients had the saved character at `selected=0`, `charType=0`.
- Both clients were deliberately changed to menu selection `1` before pressing
  Continue. The command reported `lockedCharacter=0` and the restored pair
  returned to `selected=0`, `charType=0`, with bodies present and the expected
  remote character type.
- The two native GUID slot arrays were identical before leaving, at the menu,
  and after rejoin on both clients. The Continue restore applied the same live
  snapshot revision 658 and retained the two character rows.

This closes the different-character menu selection boundary. The remaining
custody gap is nested carried contents across a leave/restore boundary. The
existing `remote-backpack-nested` acceptance only proves live remote panel
navigation, while `ItemRestingsCase`, `TransferTableRestoreMergeTests`, and
`CarriedInventoryBoundaryTests` cover the live contained set, recursive merge,
and deepest-first retirement separately. No current live case combines a
nested carried tree with Continue and then checks every child ID and parent on
both clients. Keep the ticket open until that combined acceptance exists or a
documented technical blocker names its recovery condition.

The focused custody regression selection passed 9/9 tests on 2026-12-24,
including the recursive restore merge and the entire-tree retirement case. This
is code-level evidence for the nested-row rules, not a substitute for the
missing two-client Continue acceptance.

## 2026-12-24 nested Continue acceptance

The acceptance fixture was extended to put a real `trashbag -> dogfood` tree in
the member's saved character before the existing two-entry Continue cycle.
Build `0.1.0+c652c3b5d035326393eb5816398255cae8fdb64b` on game build `27388784`,
isolated owned IP-direct pair.

- `save-continue-reentry` passed in 107.7 seconds, with zero case errors on
  either client and no log errors.
- Before save, the member's local tree named parent `4377771887` and child
  `12967706479`. The child was contained by the bag, not a top-level item.
- After the first Continue and member rejoin, both IDs were unchanged in the
  local tree. The host's transfer table listed the child in the bag's contents,
  and the kernel contained row pointed to the same parent.
- After the second Continue and member rejoin, the same parent and child IDs,
  local parent-child relation, transfer-table contents, and kernel `contained`
  relation were present again. The saved character archive also retained both
  rows. Host/member case logs were 8/0 and 4/0.

This closes the nested carried-content boundary. The ticket's exit condition is
met: ordinary registration reports remain non-destructive, boundary reports
retire absent trees deepest-first, different menu selections do not replace the
saved character, and nested carried rows converge after repeated Continue.

## Verification by build

- **2026-12-22, builds `2e5745d30`, `33e6490ed`**. Read the guest inventory on both clients through twelve checkpoints. Each read contained the four guest-owned root items. The marked water bottle survived layer changes. Matching four items on Continue alone does not establish an unchanged runtime ID.
