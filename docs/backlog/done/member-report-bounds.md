# The member reports that still have no bound

- Status: Done — batch `20261019-b` (2026-10-19): rows 1, 2 and 4 PASS; row 3 was withdrawn by the ruling below (this
  build generates no fragile crystal, so the row has no subject). The batch-a root cause is fixed and deployed
  (`+dd1fd79e`).
- Priority: Medium-High
- Category: Security / report validation
- Source: the user's 2026-10-14 request (basic checks from the game's own mechanics, never an anti-cheat) and the
  2026-10-16 direction that the validation standard becomes a general development rule.

## What it is

The survey behind `docs/architecture/member-report-validation.md` marks every report surface that arrives with no bound
(`unbounded:`); this ticket bounds the rest of them, one surface per row, each with its own evidence:

- **Section A** (reports that name another member's identity) closed 2026-10-17: its five surfaces now compare against the
  transport sender, and the census rows say so.
- **Section B** closed row by row: the container-sync reading (batch `20261017-d`), the entity-event drops (batches
  `20261019-a`/`-b`), the trader give's four rows (batch `20261018-z`), and the damaged-magnitude reading; the reach family
  was withdrawn by decision 265.
- **Section C**: the `ItemSpawn` row stays `unbounded` on purpose — the wire carries no creating cause, as the census
  records.

The pattern in all three sections is the same: a report is checked against a fact the receiver already holds, or the gap is
named, and a receiver never models what a player is able to do.

## Where it lives

`docs/architecture/member-report-validation.md` (the census these rows come from), `done/validation-and-source-checks.md`
(S1/S2a/S2b: the seam, the block drops, the building drops), `docs/evidence/sync-coverage-matrix.md` (each surface's event
and fallback policy). See the [recorded checks](#verification-by-build). The row-by-row detail this ticket used to carry is in its git
history (`git log --follow -p`).

## Verification by build

- **2026-10-17, build `53542e1d9`**. Repeat with `member-id`, `member-identity-forge`, `item-world-read`. Cases — 8 passed.
  - Passed — `WireCommandKind.ItemPickup` — one member hands an item the host already judged to ANOTHER member. `Command admission refused (no answer, as before): RecordEnemyBiteCommand actor <member-a> sender <member-a> — NotAuthorized: the bite names victim <member-b> instead of the sender.`. `… RecordEnemyLungeCommand actor <member-a> sender <member-a> — NotAuthorized: the lunge names victim <member-b> instead of the sender.`. `… RecordEnemyEffectCommand actor <member-a> sender <member-a> — NotAuthorized: the effect names victim <member-b> instead of the sender.`.
  - Passed — `NetMsg.LimbStateEvent` — a latch on another member's limb. `[WRN] [SceneStateHandler] Scene state dropped: transport=<member-a> claimed=<member-b>.` The handler's old fallback (`msg.SteamId != 0 ? msg.SteamId: sender`) is gone, so the frame neither entered `<member-b>` into the world nor earned it the entry fan-out. `[WRN] [SpeechHandler] [Speech] dropped spoofed bubble from <member-a> claiming speaker <member-b>.`. Every refusal above is the forger's own, and each was read on its own mark so no window overlaps another.
- **2026-10-17, build `e054d3326`**. Repeat with `item-hold-unreported`, `container-fill`. Cases — 8 passed. The answer names the kind: `[WRN] Kernel command rejected by host for item guest-item-2: ItemContainerSync refused (UnclaimedItem).`. The kernel row of each half carries the data: `source:kernel, kind:Carried, owner:<member>, revision:1, condition:1`. `source:kernel, kind:Contained, owner:<member>, revision:1, liquid:"water=500", condition:1` — the 500 ml is the content's own state as the statement captured it. After the settlement the reporting client still holds the tree it reported: `trashbag #guest-item-2 slot 0` with `children [{waterbottle, guest-item-3}]`, plus the child's own row reading `parentType:"trashbag"`, and the emergency light untouched in slot 3. The host answers with the child's own branch: `[WRN] Container sync from <member> refused: content item guest-item-4 of container guest-item-2 was never judged, and that member's carried-set statement already was — the statement carries a carried container's contents, so the member re-states the set instead.`. The kernel then holds both children: `contained = [{guest-item-3 → guest-item-2}, {guest-item-4 → guest-item-2}]`, `carriedCount:2, containedCount:2, terminalCount:0` — and the second child's own row reads `source:kernel, kind:Contained, owner:<member>, revision:1, condition:1`. The member's local tree still shows both under the bag.
- **2026-10-17, build `333d3a1a9`**. Cases — 3 passed.
  - Passed — A member reports a blueprint unlock for an index the host's own recipe table does not have. The control run in the SAME session: `[INF] [RecipeUnlockApply] [Crafting] recipe 0 unlocked (<sprite index=25>)` and `[Crafting] showed recipe-unlock popup`, with NO refusal line in that window. So the bound is a comparison and not a blanket rejection of whatever a member reports, and an honest unlock still lands and still reaches the member's own screen.
  - Passed — An unmodified stretch of the same session meets no refusal.
- **2026-10-18, build `ad5d3bc79`**. Repeat with `trade-drive`, `item-drop`. Cases — 4 passed. The native call on the member returned `totalBefore 0 → totalAfter 10` for `bandage` (instance `guest-item-2`, world item). The member's `/traderreport -32 222 guest-item-1 500` answered `Reported give of item #guest-item-1 worth 500 at (-32,222)`.
  - Passed — An unjudged instance and a repeated instance are refused BY NAME and credit nothing. The host's trade channel runs from 22:52:45.396 (`[Trade] snapshot n=0 members=0`) and the first forged step is 22:53:52.946: that 67-second stretch carries the real hand-in, eleven periodic snapshot rounds (`[Trade] snapshot n=11 members=1`) and **zero** `credited nothing` lines.
- **2026-10-19, build `c909fd3da`**. Repeat with `trap-drop-census`, `item-drop`, `item-world-read`, `game-console`, `runtime-entity-kill`. Cases — 2 passed, 1 failed, 1 unverified. The host applied the forged trigger and judged the drop against the target's own table: `[TrapDrop] <member>'s MineExploded at (20.0,470.0) claimed 1 drop(s) the 1 row(s) of the entities this host's own application destroyed or damaged cannot produce — refused by name (bandage@0.50), 0 drop(s) accepted and relayed.` — the TABLE arm, not the empty-bounds or non-carrier arm.
  - Failed — An ordinary event's drops land whole. The kernel's world rows therefore never contain `guest-item-3`, so the drop exists only as the host's presentation: a save/rejoin loses it. Root cause below.
  - Unverified — A fragile-crystal break, read on the machine. This run's world carries no fragile crystal to break. Layer 0 held nine crystal-prefab buildings and layer 1 thirteen, and the probe found ZERO `CrystalBehaviour` components on either — the effect carrier the kind lives on is absent, so no fragile crystal exists to generate, summon or break. The run descended one layer and re-read rather than assume. Every `[TrapDrop]` line in the run is the one the forge provoked (23:31:58.317), and the stretch from the run mark to that step — 23:27:05.604 → 23:31:58.317, four minutes fifty-three seconds — carries none; the member's `[ItemReject]` count is exactly one, the forge's answer.
- **2026-10-19, build `dd1fd79ea`**. Repeat with `container-read`. Cases — 3 passed, 1 unverified.
  - Passed — A member's destructive event with a drop its tables cannot produce is refused by name on the host and destroyed on the reporter. The member rolled `scrapmetal` id `guest-item-2` into the event (`[ItemTrapDrop]`, `[TrapDropFlush] drops=1`), the host applied the event and materialized the drop with **no rejection line**, and the host kernel's `world` table holds `{"id":"guest-item-2","type":"scrapmetal"}`; the member's copy is the same id and skips duplicate materialization.
  - Unverified — A fragile-crystal break, read on the machine. Two layers scanned with inactive objects included carry 28 crystal-prefab buildings and ZERO `CrystalBehaviour` components. The seven prefabs the generator loads all answer `hasBehaviour=false`.
  - Passed — An unmodified session meets no refusal.
- The second trader session used `fca798dc` after a documentation-only change. The container sync review subsequently verified deployment of `44525454`. That tools update did not supply an additional gameplay verdict.
