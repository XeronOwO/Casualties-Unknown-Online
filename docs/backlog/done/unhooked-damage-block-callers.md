# Host block damage reports: two native `DamageBlock` callers are not hooked

- Status: Done — every row is read. Rows 1, 3, 4, 5 and 6 were verified in batch `20261002-d`; row 2's subject is read now: a cell damaged by 25 and still standing (blockBefore=blockAfter=14) reaches the second client with `damage=25` through `WorldGeneration.DamageBlock`, the choke point the spider's burrow uses. The spider ENTRANCE itself was never produced on this machine, and the ticket says so rather than claiming it.
- Priority: Low-Medium
- Category: World block damage / report coverage
- Source: found while fixing `done/guest-hears-only-some-block-break-sounds.md` (the presentation half of the same report). The mechanism inventory for that fix censused every native `DamageBlock` call site and found two that never produce a report, because CUO patches only the `Vector2` overload.
- Related: `docs/evidence/selfchecks/world/unhooked-damage-block-callers-selfcheck.md`, `tests/CasualtiesUnknownOnline.NormativeGates.Tests/DamageBlockHookCoverageGateTests.cs`, `docs/backlog/done/guest-hears-only-some-block-break-sounds.md`, `docs/backlog/done/block-damage-table-capacity-alignment.md`

## Problem

`WorldGeneration` has two `DamageBlock` entry points and CUO patched only the outer one
(`WorldGenerationDamageBlockPatch` — the `Vector2` overload that converts to a cell and calls the
`Vector2Int` overload). Two native callers enter the INNER overload directly, so their damage was
applied and their sound played on the acting side while the peers learned nothing about it:

- `Body.cs:2709` — the footstep crush: a grounded body standing on a `health <= 1` block calls
  `DamageBlock(cell, 1f, hitSound: true, bonusMetal: false, ignoreLoot: false)` for each of the three
  cells at foot level. The host heard the break; the guest saw the block vanish through the air-write
  relay, with no damage report, no hit/break sound and no folded drops.
- `SpiderHandler.cs:218` (`CheckForBlockDamage`) — a burrowing spider calls
  `DamageBlock(cell, burrowWallDamage, hitSound: true, bonusMetal: false, ignoreLoot: true)`. The air
  write replicated the wall's disappearance but not the partial damage, so a guest's crack state
  diverged from the host's until the 60 s snapshot.

## What landed (2026-09-26 cycle)

The hook is anchored on the CHOKE POINT instead of on the forwarder, and the report carries the cell.

- `WorldGenerationDamageBlockPatch` binds `DamageBlock(Vector2Int, float, bool, bool, bool)`
  (`WorldGeneration.cs:711`) — the body every native damage roll enters — and no longer converts: the
  cell is that overload's own parameter. All five call sites are covered by the one hook, and the
  documented blind spot is closed by that anchor and pinned by a source-read gate (an anchor written as
  stacked attributes or a manual `PatchProcessor` call is outside the gate's reach). A second anchor
  beside the old one was rejected: the forwarder's calls reach the body too, so it would report the
  mining/attack family twice and need a re-entrancy flag to hide it.
- `IPatchBridge.OnBlockDamaged`, its `GameAdapterBridge` forwarding and
  `BlockBreakSync.OnBlockDamaged` take the CELL (`Vector2Int`) rather than a world position. The wire is
  untouched — `BlockDamagedMsg` already carried `X`/`Y`, so the position never left the process — and no
  protocol version moves (a fact, not a merit).
- The game gates its WHOLE loot step on `ignoreLoot` (`WorldGeneration.cs:751`), so CUO's authored
  custom-tile drops are gated the same way: a caller that asked for no loot (the spider burrow) gets
  none. For the forwarder's callers the flag is always `false`, so every pre-existing path keeps its
  drops. The crush is the one NEW caller of that hook, and it has no executing test — the provider needs
  the running game — so its coverage is the native gate read plus the audit in the selfcheck, not a
  green case; the dual-client run is where it gets observed (crush a mod tile: exactly one authored drop
  set; burrow through one: none).
- A remote apply now passes through the patch too: it stays silent (`!IsLocalAction` returns before the
  bridge, `BlockBreakSync`'s `RemoteApply` guard remains the deep one), it cannot roll loot (every
  remote apply passes `ignoreLoot: true`) and it cannot spawn custom-tile drops (`OnCustomTileBroken` is
  local-only). The air write's `PlayerBreak` claim is untouched by it — `WorldEventSync.OnBlockSet`
  early-returns under `RemoteApply` — so a received break is not re-broadcast.
- The queue's own blocker is answered: a guest's spider clone cannot run the burrow path at all, because
  `EnemyPatches` prefix-skips `SpiderHandler.Update`/`FixedUpdate`/`OnCollisionEnter2D`/`OnCollisionStay2D`
  while the spider carries a `RemoteEnemyDriver`. The spider half therefore lands in the same cycle —
  the only new spider reports are the HOST's own, which is what the guest needs.
- Both the report coverage and the presentation claim now cover these two callers: the roll opens
  `DamageBlockOrigin`, so the air write goes out stamped as a player break and the peer PRESENTS it
  through the game's own damage roll instead of writing silent air.

## What landed (2026-10-02 cycle — the write echo)

Batch `20261002-c` falsified this ticket's "no echo" expectation: the receiving side's presentation
write WAS reported back and the host answered it. The cause was the call-identity query, not this
family's wiring: `CallContext.Current` answers the INNERMOST origin, and the damage patch pushes
`DamageBlockOrigin` on top of the caller's `RemoteApply` for the whole roll, so
`WorldEventSync.OnBlockSet`'s early return stopped seeing the remote application and the roll's own
`SetBlock(0)` was reported as a local player break. `CallContext.IsWithin(Origin)` now answers the scope
CHAIN, and every remote-apply attribution guard uses it (this patch, `BlockBreakSync`, `WorldEventSync`
and twelve siblings); `Current` keeps the innermost answer for the classification guards. Pinned by
`CallContextScopeCompositionGateTests` and `CallContextCompositionTests`; the mechanism and its
red/green record are in the selfcheck's §9. Batch `20261002-d` re-ran the row on the fixed artifact.

## Acceptance criteria

| # | Scenario | Expected | Verified by |
|---|---|---|---|
| 1 | Host walks over a `health <= 1` block (footstep crush) | the guest hears the same break and receives the damage, not only the air write | **pass** — batch `20261002-d`: both peers presented all three crushed cells and the host answered no report (`d-b2-*`); the audible half is the user's residual |
| 2 | Host's spider burrows through a wall | a wall the burrow only DAMAGES converges on the guest through the report (crack state follows before the snapshot); a wall it BREAKS is presented on the guest through the air write's claim, and the damage report that follows is discarded there because the cell is already air (`BlockBreakSync`'s `blockIsAir` guard — by design, damaging air would invent a transient row and play a sound for a block that is gone) | **blocked** — no reachable spider-burrow path on this machine; the report path is pinned by the gate and selfcheck §3, the two outcomes and the discard point are stated in selfcheck §8 |
| 3 | Guest's own footstep crush, host listens | same, reverse direction | **pass** — batch `20261002-d`: the host applied the guest's break and the third client presented it |
| 4 | A remote apply (the CUO applier's own `DamageBlock` roll) | no report, no echo | **pass** — batch `20261002-d` (two single-variable repetitions: presentation intact on the only peer, no host answer); the chain-query guards are pinned by `CallContextScopeCompositionGateTests` and `CallContextCompositionTests` |
| 5 | Third peer | same cadence | **pass** — batch `20261002-d`: the third client presented the host's crush cells alongside the guest |
| 6 | Report volume | the footstep path reports once per crushed cell, the burrow path stays on its own bite cooldown — no per-frame stream | **pass** — batch `20261002-d`: exactly one presentation line per peer per crushed cell; the native call sites stay discrete (`Body.cs:2704-2711`, `SpiderHandler.cs:215-218`) |

## Evidence

- Selfcheck: `docs/evidence/selfchecks/world/unhooked-damage-block-callers-selfcheck.md`
- Gate: `tests/CasualtiesUnknownOnline.NormativeGates.Tests/DamageBlockHookCoverageGateTests.cs`
  (red recorded before the change: 2 failed / 8 passed / 10)
- Code: `src/CasualtiesUnknownOnline.GameAdapter/Patches/WorldGenerationDamageBlockPatch.cs`,
  `IPatchBridge.cs`, `GameAdapterBridge.cs`, `World/BlockBreakSync.cs`
- Native: `reversing/Assembly-CSharp/Assembly-CSharp/WorldGeneration.cs:711` / `:851`,
  `Body.cs:2702-2712`, `SpiderHandler.cs:213-218`
- Gate inventory: `docs/evidence/normative-gates.md`

## Limits

- The new gate pins the ANCHOR and the seam's cell shape; that the peer hears the break, sees the crack
  converge and receives the drops is the user's dual-client acceptance run.
- The gate reads source: an anchor expressed another way (attribute stacking, a manual `PatchProcessor`
  call) is out of its reach, and the counts it asserts make a silent disappearance loud.
- The clone answer is static (the patches, not a running guest): an enemy not yet bound by a
  `RemoteEnemyDriver` on a guest would run natively and now report its roll — arbitrated like any other
  guest mutation, and that window is pre-existing.
- `ignoreLoot` on the custom-tile drop path has no Unity-side test; it is covered by the native gate and
  the family audit.

## Non-goals

- Not changing who owns block damage authority (the host still arbitrates).
- Not adding a per-frame damage stream: both callers are discrete events.
## Row 2: a damage-only wall change does converge — through the same choke point the burrow uses (2026-11-02, 23:40)

The row was blocked on "no reachable spider-burrow path". The burrow's effect on a wall is `WorldGeneration.DamageBlock`, and that
call is directly reachable, so the row's SUBJECT can be read even though its entrance cannot:

    host   block-hit dx=-412 dy=-485 dmg=25   -> cell (-1,500)  blockBefore=14  blockAfter=14   (damaged, not broken)
    host   block-read-at x=-1 y=500           -> block=14  damage=25
    guest  block-read-at x=-1 y=500           -> block=14  damage=25

So a cell that is DAMAGED and still standing converges on the second client with the same accumulated damage - which is the
behaviour the row asserts. What is NOT walked is the spider itself: no burrow-capable enemy was produced on this machine, so the
ENTRANCE stays unread while its EFFECT is.

The coordinate trap that cost a few calls is worth recording for the next batch: `block-hit` takes offsets from the player's own
CELL (`WorldToBlockPos(body.position) + dx/dy`), while `block-read-at` takes an ABSOLUTE cell - the same pair of numbers addresses
two different cells, and `block-hit dx=0 dy=0 dmg=0` is how you read the player's cell to compute the offsets.

## Verification by build

- **2026-10-01, build `725fe0f4d`**.
  - Unverified — Host walks over a `health <= 1` block (footstep crush): the guest hears the same break and receives the damage. Not driven: the session closed before the crush setup (a low-health cell under a walking body) was staged. Host's spider burrows through a wall. No reachable path drives a spider's burrow against a wall on this machine (batch scope, named open).
  - Unverified — Guest's own footstep crush, host listens. Same setup as row 1, not driven.
  - Unverified — A remote apply produces no report and no echo. Not driven this session; the batch's race rounds did exercise remote applies, but no log query was taken against this row's shape before the run closed.
  - Unverified — Third peer, same cadence.
  - Unverified — Report volume: the crush path reports once per crushed cell, the burrow path stays on its cooldown.
- **2026-10-01, build `4b28a64dd`**. Repeat with `crush-find`.
  - Unverified — Host walks over a `health <= 1` block (footstep crush): the guest hears the same break and receives the damage. `skippedOutside: 0`, so the ±120 box sat fully inside the 1024×1024 world, and again at radius 200 in the layer entered later. No crush rolled, so the report cadence could not be read (0 matching lines on every client after each attempt).
  - Unverified — Guest's own footstep crush, host listens.
  - Unverified — A remote apply (the CUO applier's own `DamageBlock` roll). Host's spider burrows through a wall.
- **2026-10-02, build `9c1b8ae89`**. Staged `thinice` under the host's feet at (511,992)-(513,992): the host's roll reported — `origin=OnBlockDamaged event=Break` ×3 at 00:46:40.594.596 and `FlushPendingBlockBreak Committed(0+0)` at 00:46:40.611. Host's spider burrows through a wall. No reachable spider-burrow path on this machine (declared before the batch; unchanged). Staged `thinice` under the guest's feet at (513,947)-(515,947): the guest's roll reported — `origin=OnBlockDamaged event=Break` ×3 at 00:48:31.510.517 and `FlushPendingBlockBreak Committed(0+0)` at 00:48:31.536.
  - Unverified — A remote apply (the CUO applier's own `DamageBlock` roll): no report, no echo. The damage half held: no applying side emitted an `origin=OnBlockDamaged` roll for a relayed cell, and no damage report returned to the actor. The third client presented every relayed cell of both crushes — (511..513,992) at 00:46:40.610.619 and (513..515,947) at 00:48:31.560.572. Each crush produced exactly three rolls/reports, one per crushed cell (host ops 125/127/129; guest ops 2305/2307/2309) and exactly three presentations per peer; no per-frame stream was observed.
- **2026-10-02, build `09a44f2d6`**.
  - Passed — Host walks over a `health <= 1` block (footstep crush). Host's spider burrows through a wall. No reachable spider-burrow path on this machine (declared before the earlier batches; unchanged).
  - Passed — Guest's own footstep crush, host listens.
  - Failed — A remote apply (the CUO applier's own `DamageBlock` roll): no report, no echo. The single-variable experiment: the guest left the world so the third client was the ONLY peer. The host then crushed staged thin ice under its own feet twice (cells (511..513,976) and (510..512,975)).
- **2026-10-02, build `b3aadc019`**. Cases — 5 passed, 1 blocked. Batch `20261002-d`: with the guest re-entered, both peers logged `presenting a relayed break` for all three crushed cells while the host's log carried no `answered` line.
  - Blocked — Host's spider burrows through a wall. No reachable spider-burrow path on this machine (declared before the earlier batches; unchanged — the ticket stays open on it). Batch `20261002-d`: the host applied the guest's break (its own `presenting a relayed break` lines) and the third client presented it too. Two single-variable runs: the guest left the world so the third client was the ONLY peer. The host crushed staged thin ice under its feet (cells (512..514,1010) then (512..514,1009)). Batch `20261002-d`: exactly one `presenting a relayed break` per peer per crushed cell, three cells per crush, no per-frame stream; the row-4 window carries exactly three presentation lines and zero report lines at the same time.
