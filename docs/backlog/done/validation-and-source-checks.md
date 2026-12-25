# Source, permission and data checks on what a member reports

- Status: Done — all seven acceptance rows are read and PASS on the machine (S1a/S1b landed 2026-10-14, S2a 2026-10-16,
  S2b 2026-10-16, S3a/S3b 2026-10-17, row 7 on batch `20261017-o`).
- Priority: Medium-High
- Category: Security / report validation
- Source: the user promoted this on 2026-10-14 (it was `future/strict-validation-anti-cheat.md`, deferred); the old ticket
  stays as the inventory behind it.

## What it is

Every report a member sends is checked against a fact the receiver already holds, or the gap is named — never against a
model of what a player is able to do:

- **S1 — the sender.** A report naming another member's identity compares against the transport sender.
- **S2 — the known population.** A block or building drop must name something the host's own table holds; a forged drop is
  refused by name, nothing is registered or relayed, and the breaker's own roll still answers.
- **S3 — the item's own data.** An item use must name an item the host records (S3a) and land in a state that permits it
  (S3b: the native use travels under its own wire kind and the host bounds it with `ItemInfo.usable`).

A receiver that cannot check a report names the gap in the census (`docs/architecture/member-report-validation.md`) rather
than inventing a bound.

## Where it lives

`docs/architecture/member-report-validation.md` (the census), `done/member-report-bounds.md` (the surfaces this ticket did
not get to), and `docs/evidence/sync-coverage-matrix.md` (each surface's event and fallback policy). The stage-by-stage detail this ticket used to carry is
in its git history (`git log --follow -p`).

## Verification by build

- **2026-10-14, build `16c0d6034`**. Cases — 6 passed. The host's kernel did not move: … (283 rows, global revision 710) versus `g2-host-row-after-…` — identical, every revision and condition unchanged.
  - Passed — A member's command report is refused unless the host's rule grants it (the console verb half). No answer reached the sender: holds exactly ONE line, the host-only refusal — this shape is dropped in silence, as its own rule says.
  - Passed — A member syncs ANOTHER MEMBER'S CONTAINER (the parent half). Forged from the guest with the GUEST's own container as the parent and the HOST's carried item as the child:.: `Command admission refused (no answer, as before): SyncContainerItemsCommand— child host-item-280 is another member's (carried or installed), so it cannot be moved into the sender's container.` The item did not move. Nothing before them: joining, entering the world, the fixtures and the host's own console writes produced none.
- **2026-10-16, build `8605a34c0`**. Repeat with `block-drop-forge`, `block-hit`. Cases — 3 passed.
  - Passed — A block break whose drops are outside the block's own table: refused by name on the host, the client rolls its drops back, both sides agree. Run 7's ordinary break is the game's own roll, not a forge: — `block-hit` at the member's own cell (514,998), `before=9, after=0`, i.e. the game's `DamageBlock` really broke it and rolled its drop — and reads `[INF] [BlockBreakSync] <member>'s break at (514,998) accepted — 1 block drop(s) + 0 building drop(s) registered + relayed.` with NO refusal line anywhere in the window.
  - Passed — An ordinary session, unmodified clients: nothing changes, no new refusals.
- **2026-10-16, builds `9124a859c`, `32e4b857c`**. Compare a forged death report without a matching dying building with a real member break. The former was refused and the actual blobflesh drop was accepted. The mechanism did not bound roll frequency. Reach was a separate finding.
- **2026-10-17, build `cddbe9548`**. Repeat with `carried-registration`, `building-support-cells`, `block-drop-forge`, `item-use-forge`, `net-receive-blackout`. Cases — 9 passed. `recorded:true`, `recordedKind:"Carried"`, `recordedOwner:"<member>"`, `recordedCondition:0.62`, `recordedRevision:1`. The host's own line: `Accepted-first missing carried update for item <item> from <member>: spawned carried fact.` (18:10:52.315). And its clone fact table applied the same row to the member's snapshot 2 ms earlier.
  - Passed — The creation claim arrives LATER and is judged — the documented order. Unchanged by the statement, `held:true`, `localCondition:0.62`, and the member's mirror now records the same row (`recorded:true`, `0.62`, revision 1). Host log 18:13:29.049: `[BuildingSupport] captured 6 drop row(s) from 2 building(s) losing support at cell (215,14) — 2 were still unmarked and were marked here`, with one `marked remote death` line per building. Host log 18:13:29.066: `[BlockBreak] <member>'s break at (215,14) accepted as this generation's lost air write — 0 block drop(s) + 1 building drop(s) registered + relayed`; the member materialized the relayed drop (`[ItemSpawn] materializing blobflesh (id <drop>) at (215.0,14.0)`). Host log 18:13:29.080, 31 ms after the first: `[BuildingSupport] captured 6 drop row(s) from 2 building(s) losing support at cell (215,14) — 0 were still unmarked and were marked here` — same row count, same building count, the marker now present, and the entity still alive because its death is applied on its own next `Update`.
- **2026-10-17, build `feed95c08`**. Cases — 5 passed. Its use reports itself — `[ItemUsed] energydrink (id guest-item-7) reported (digest)` — and the host refuses it BY NAME: `[WRN] Kernel command from <member> refused: item guest-item-7 was never judged, and that member's carried-set statement already was — a use report is not the creation claim for what a member carries, so the member re-states the set instead.`. The answer names the kind: `[WRN] Kernel command rejected by host for item guest-item-7: ItemUpdateState refused (UnclaimedItem)`. The host's registration line follows the refusal in the same second: `[INF] Registered 1/4 carried items of <member> in the transfer table (3 already registered, 0 refused by the kernel)`.
  - Passed — The refusal does not destroy the member's copy. The world-entry window (world entry → before the forged use) carries ZERO S3a refusals — `0 line(s)` over 849,746 bytes of host log.
- **2026-10-17, build `f76644c3f`**. Repeat with `item-hold-unreported`, `building-support-cells`. Cases — 7 passed. UseNotPermitted: item <id> is 'bandage', whose own data says no native use exists (ItemInfo.usable is clear). The member receives it: `Kernel command rejected by host for item <id>: ItemUse refused (UseNotPermitted).`. The pair is read on both ends of the settlement: applies `condition 0.4` and reads the local object back at `localCondition: 0.4` while the record says `recordedCondition: 1`.
  - Passed — The host's own row is unchanged. The ordinary stretch before the first forged report (world entry → the first `mark`, ~52 s of play, registration and item traffic) carries none. The SAME forged shape, with an item whose own data DOES mark it usable, is admitted. Forges a `painkillers` use (`usable:true`) at `condition 0.5`.
  - Passed — An ordinary native use still passes, and lands as the holder's fact (row 6's S3b half).
