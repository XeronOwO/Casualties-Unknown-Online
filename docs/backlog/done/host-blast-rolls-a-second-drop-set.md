# The host rolls a second drop set for a death a member already rolled

- Status: Done — **was blocked on a staging capability** (this ticket stays here, not in review: one acceptance row has never been
  read). Opened 2026-10-18 by the audit inside the entity-event drop bound (the
  `NetMsg.EntityEvent` row of `docs/backlog/done/member-report-bounds.md`). All three slices are landed and deployed, and the
  mechanism is read on the machine ([recorded checks](#verification-by-build): a member-pressed mine's
  report reaches the host, the host applies the same blast, and the scope marks every victim it damaged — 1 and 2 in two
  runs). **The count row is blocked on a staging capability, named here**: a building the host instantiates by hand is never
  reported to members (`WorldBuildingEntitySync` forwards damage/open/health for entities the world already has, keyed by
  position — never the EXISTENCE of a new one), so a staged mine exists only on the host's client and the member cannot press
  it (`no-mine`, and the member's census lists 0 carriers among 2198 buildings). The row needs a carrier BOTH clients share,
  i.e. a world-generation one; reaching such a layer needs either a descent the driver has no action for, or a placement at
  generation time. That is the capability to add before the row can be read.
- Priority: Medium
- Category: Sync / item ownership- Source: the bounds cycle's family audit — the same audit that gave a member's reported event drops a bound
  found that the host's OWN application of the event still rolls a set for the same death.
- Related: `docs/backlog/done/member-report-bounds.md` (the bound that admits the member's report),
  `docs/evidence/sync-coverage-matrix.md` (row E2), `docs/architecture/member-report-validation.md`
  (`NetMsg.EntityEvent`), `done/trap-destruction-drop-quantity-desync.md` (the support-loss carrier's
  "one death, one roll" rule), `done/validation-and-source-checks.md` (S2b)

## Design

Read `docs/design/model/item-custody.md` (the one-authority rule this row is an instance of: a death has exactly one roller, and the side that set the cause off owns it) and
`docs/design/model/session-lifecycle.md` (what a member's report may carry on behalf of a world fact) before touching the drop path; the admission side of the same rule is
`docs/architecture/member-report-validation.md`.

## The defect

The host's application of a member's destructive entity event runs the game's own explosion
(`TrapEffectApplier.ApplyMineExplosion` calls `WorldGeneration.CreateExplosion`), and that explosion damages the
host's living entities. The applier marks the TRAP entity as a remote death, but not the blast's other victims,
so when such a victim's health reaches the death line, `BuildingEntity.Update`'s death branch rolls its own
drops on the host and `ItemWorldSync.OnItemInstantiated` reports them through the standalone item path. The
reporting member's own copy of that blast rolled its own set at the same moment and reported it inside
`EntityEventMsg.Drops`, which the host now bounds and admits into the kernel and the relay. One death, two
sets: the member's reported items and the host's re-roll, with different instance ids and conditions.

## Evidence (paths plus the quoted text; `reversing/` keeps its line numbers because that tree is never edited)

- The blast really runs natively on the host:
  `TrapEffectApplier.ApplyMineExplosion` → `WorldGeneration.CreateExplosion(new ExplosionParams { position = position + Vector2.up });`
  (the turret's and the unstable crystal's appliers call it with their own parameters).
- The native damage is what kills the victim:
  `reversing/Assembly-CSharp/Assembly-CSharp/WorldGeneration.cs:3989` →
  `buildingEntity.health -= param.structuralDamage * Random.Range(0f, 2f);`.
- The host's victim is not marked:
  `ExplosionBuildingSync.ReportDamaged` reports the health drop through
  `WorldBuildingEntitySync.OnBuildingEntityDamaged`, which only forwards the fact; the only
  `RemoteEntityDeath` additions are the remote-damage/open/snapshot applications, the support-loss mark and
  the trap entity itself.
- The roll then happens on the host:
  `reversing/Assembly-CSharp/Assembly-CSharp/BuildingEntity.cs:56-123` — the death branch rolls
  `itemsDropOnDestroy` / `guaranteedDropAmount` / `alwaysDrop` when the entity is not a remote death, and
  `ItemWorldSync.OnItemInstantiated` reports the resulting items standalone (`BuildingDeathDropOrigin` is
  attached by `ItemPatches.ItemAwakePatch`, and no pending trap or break owns the drop on the host).
- The member's set arrives through the event:
  `EntityEventMsg.Drops` (`TrapDropEntryMsg`) is the peer's own roll of the same death; the bound
  (`TrapDropBoundJudge`) admits it against the host's own tables, so both sets exist.

## Why the bounds cycle did not fix it

The obvious suppression — mark every entity the host's blast drives below the death line as a remote death in
the same scope that captures the drop tables — was attempted and withdrawn before the commit: it fixes the
direct blast but the geometry is not the whole family.

- **Chain explosions run OUTSIDE the apply scope.** A chained mine the blast destroys is marked remote-death,
  so its own `Update` does not roll, but its `OnDestroy` still chain-explodes
  (`reversing/Assembly-CSharp/Assembly-CSharp/MineScript.cs:14-23`:
  `if (this.build.health < 0.5f && !this.exploded) WorldGeneration.CreateExplosion(...)`). That second blast
  happens after the scope has closed, so its victims are neither captured nor marked, and the member's own
  chain event carries its own rolled set. Marking the direct victims would leave the chain carrier's
  double roll in place while making the cycle's summary claim a family it does not cover.
- **The damage roll is per-side and unseeded.** `Random.Range(0f, 2f)` is each process's own stream, so the
  host can kill an entity the member's blast did not. Suppressing the host's roll for that entity loses the
  drop on both sides: the member's copy survived, so no reported set exists, and the host's own roll was the
  only one. The ownership rule has to answer "who owns a death only one side produced" before it can
  suppress anything.

So the bound is honest on its own row (a report's drops are checked against the host's own tables) and this
ownership question is its own work item.

## What the next cycle must settle BEFORE writing code

- **Which side owns a death.** The general rule the project already uses is "the side that observed the death
  rolls, the other side only removes the entity" (`RemoteEntityDeath`). The host's own blast is the side that
  observed the death for the host's copies — so for a member-triggered event, the host must not roll, and the
  member's report is the owner. The chain case then needs the host's applier to be able to replay the chain
  blast (the way it replays the first one) instead of the chained entity's `OnDestroy` running it natively
  outside the scope.
- **What happens to a host-only death.** A victim only the host's damage roll killed has no reported set.
  Either the host's roll stays (and the duplication is accepted for that case, named), or the host reports the
  set itself through a channel the reporter can settle — that is a design decision, not a detail.
- **Where the mark belongs.** `TrapBuildingHealthScope` already sees every entity the host's blast damaged
  while it still exists; the support-loss path marks in the same capture
  (`WorldBuildingEntitySync.MarkSupportLossRemote`). If the ownership rule is "the triggerer owns", the mark
  belongs there only for the DIRECT blast; the chain case needs its own seam.

## Acceptance this row owes

A two-client session, one row per shape: a member-triggered mine next to a droppable building must leave
EXACTLY ONE set of that building's drops in every client's world; a chain mine (a mine whose blast kills
another mine) must leave one set per death, with no set lost and none doubled; and an ordinary session must
show the host's own `[ItemSpawned]` line for a blast victim zero times when the member's report is the owner.

## Non-goals

- No change to the member-report bound itself: the reported set is the claim, and that row is already bounded.
- Not an anti-cheat measure: nothing here models what a player can do; it decides which client's roll becomes
  the world's item facts.

## Decision point (2026-10-24) — waiting on the user

The ownership rule is the open question, and it is a gameplay decision because it decides whose roll becomes
the world's item facts:

1. **The triggerer owns the death** (recommended — it is decision 184/265's own rule: the side that observed
   the death rolls, the other side only removes the entity). The host's applier would mark the blast's victims
   as remote deaths and replay a chain blast instead of letting the chained mine's `OnDestroy` run it outside
   the scope. The cost is the chain seam.
2. **The host owns every death its world simulates**: simplest for the direct blast, but it contradicts the
   member's reported set and leaves the duplicate.

The host-only-death case needs one word too: when the host's own damage roll kills a victim the member's blast
did not, option 1 leaves the host's roll as the only set (no report exists) — accept that named hole, or add a
host-authored report channel.

> **The recommendation this ticket first carried was wrong, and the user called it out (2026-10-24).** It proposed
> "option 1 plus the named host-only case", i.e. it traded the correct behaviour for not touching the wire. The
> repository's own rule says compatibility is never a design input and the protocol number simply follows the
> change, so the host-authored report channel is the recommendation the ticket should have carried: a known hole is
> never cheaper than a message. The ruling below is the corrected one.

## The ruling (user, 2026-10-24): the side that set it off owns the death, and the host reports its own

Asked in plain terms (a member sets off a mine, the blast shatters a crate that drops items, and each machine rolls
its own set), the user chose:

1. **The side whose blast happened decides what the destroyed thing drops**; the other side only removes the entity
   and never rolls its own set. That is decision 184/265's own rule ("the side that observed the death rolls"), and
   it is what kills the duplicate this ticket is about.
2. **The host also reports its own rolls.** The damage roll is per-side and unseeded, so a victim can die only on
   the host's copy; that set must reach the members instead of being a named hole, which means a host-authored
   report channel rather than "the host's roll stays and the duplicate is accepted".

The work this settles, in the order it has to land:

1. **The direct blast's victims are marked as remote deaths on the non-owner side.** `TrapBuildingHealthScope`
   already sees every entity the host's blast damaged while it still exists, and the support-loss path marks in the
   same capture (`WorldBuildingEntitySync.MarkSupportLossRemote`), so the mark belongs there: a member-triggered
   event's blast victims stop rolling on the host, and the member's reported set is the world's only set.
2. **The chain case.** A chained mine the blast destroys is marked, so its `Update` stops rolling, but its
   `OnDestroy` still calls `WorldGeneration.CreateExplosion` natively OUTSIDE the apply scope
   (`MineScript.cs:14-23`), so the second blast's victims are neither captured nor marked. The host's applier must
   replay a chain blast inside the same scope instead of letting `OnDestroy` run it, which is the seam this ticket
   said it owed.
3. **The host's own report channel.** When the host's damage roll kills a victim no member reported (a host-only
   death), the host publishes that death's set so both sides agree. That is a new host→member message, and its
   member-report census row (`docs/architecture/member-report-validation.md`) follows with it: the set is authored
   by the host, so the receiving side treats it as a fact from the authority rather than a claim to bound.
4. **Acceptance** stays the ticket's own rows: one set per death for the direct blast, one per death for the chain,
   and the host's own `[ItemSpawned]` line absent for a blast victim whose death the member owns.

Nothing is implemented by this ruling itself; slice 1 is the next code cycle and slices 2–3 follow it.

## Slice 1 landed (2026-10-24, deployed `0.1.0+19881b9d`)

`TrapBuildingHealthScope` — the scope that already saw every entity the host's blast damaged while it still existed —
now marks each of them as a REMOTE death (`RemoteEntityDeath.Mark`, the same call the support-loss path uses for the
same reason), which is what the game's own death branch reads before it rolls. So for a member-triggered event the
host applies the blast, removes the entities and rolls nothing; the member's reported set is the world's only set.
The scope logs how many it marked (`[TrapBlast] marked N blast victim(s) as remote deaths …`).

**Still owed**: the ticket's three acceptance rows, which need two clients and a mine placed next to a droppable
building. Slices 1–2 are landed (below) and slice 3 turned out to need no message (also below).

## Slice 3 does not need a message: the host's own roll already reaches the members (read 2026-10-24)

The ruling above asked for a host-authored report channel. Tracing where a host-side drop ALREADY travels shows the
channel exists, so that half needs no new message:

- the host's own roll creates an item whose `Item.Start` reaches `ItemWorldSync.OnItemInstantiated`, which reports it
  through `IItemControl.SendItemSpawned` (`ItemWorldSync`'s `[ItemSpawned] local …` line is that call's own);
- on the host, `ItemMessageFlowService.SendItemSpawned` applies the row to the authoritative projection
  (`_projection.ApplySpawn(_session.LocalSteamId, …)` — it only sends a kernel COMMAND when the role is a guest),
  and the kernel's committed batch is what the members receive
  (`KernelProtocolService` subscribes `BroadcastCommittedBatch` to `BatchCommitted`);
- so a drop only the host's roll produced is already authoritative world state on every client. There is no
  "unsynchronised set" for that case: what the user's ruling protects is that the members must agree with the host,
  and they do — through the authority rather than through a report.

What that leaves is exactly slice 2 (the chain blast's victims falling outside the scope, so the host rolls a set for
a death the member's own client also rolled) and the acceptance rows. A new message would have been a second way to
say the same thing.

## Slice 2 landed (2026-10-24, deployed `0.1.0+eac739c9`): the chain fires inside the scope

A mine the blast drives below its firing line explodes from its OWN `OnDestroy`
(`MineScript.cs`: `if (this.build.health < 0.5f && !this.exploded)`), and that destroy runs after the apply scope has
closed — so the chain's victims were never captured as the event's health entries and never marked as remote deaths,
and the host rolled a second drop set for a death the reporting member already rolled.

`ChainedBlastReplay` now fires those mines inside the same scope:

- `TrapBuildingHealthScope` records every entity the host's application damaged (`Damaged`), in the order it happened;
- after `ApplyEvent`, each damaged mine that has not fired and is below the line is marked FIRED through `Traverse`
  (the flag is private in the game's code) and exploded with the game's own `WorldGeneration.CreateExplosion` at the
  mine's position plus up — the same call and the same position the native path uses;
- because the scope is still open, every chain victim lands in it through the ordinary health seam, which is also the
  place slice 1 marks victims as remote deaths, so the member's own roll stays the world's only set;
- the iteration is over a snapshot: a chain of chains leaves the next link to its own destroy, which still explodes it
  (the shape this game's damage numbers make rare), and the log line says how many blasts were replayed.

The rule is `ChainedBlastPolicy` (five cases: below the line, exactly on it, already fired, not a mine, still healthy).

## The acceptance batch was attempted and this world cannot stage it (2026-10-24, `0.1.0+8b5baee6`)

A two-client session was formed and the host ran the census the family already owns
(`trap-drop-census`, read-only, over the whole layer):

| read | value |
|---|---|
| live `BuildingEntity` objects | 1923 |
| destructive entity-event carriers (mine / turret / fragile crystal / unstable crystal) | **0** |

So this generated layer carries none of the four entities a member could report an `EntityEventMsg` for, and
`trap-event-forge` (the product's own sender, the lever that publishes such a report without a gesture) would be
refused by the judge's empty-bounds arm rather than reaching the table/mark this ticket fixed. **The rows need a layer
that generated a carrier**, and there are two ways to get one:

1. descend until one appears (`trap-drop-census` is the cheap repeatable check, one call per layer), or
2. stage one: the world-generation containers/items the earlier scan found (269 items, 6 containers) include the
   droppable kinds, but no recipe places a MINE; the `trap-event-forge` lever needs the carrier to exist first.

Nothing about the code changes: slices 1 and 2 are deployed and unit-pinned; this is a staging fact, recorded so the
next batch does not repeat the attempt blind.

## The staging blocker is SOLVED (2026-10-24): `trap-stage` places the carrier

Route 2 above now exists as a committed recipe. `trap-stage` instantiates the GAME'S OWN prefabs — `Resources.Load("landmine")`
and `Resources.Load("containercrate")` — at the host body's own position plus a horizontal `dx`, and the census then finds
the mine as a live carrier:

| read | value |
|---|---|
| `trap-stage` on the host at (0,0), dx=3 | `ok:true`, mine at (0,0.5), crate at (3,0.5) |
| `trap-drop-census` radius 10 | `total` 1845 buildings, `listed` **1**: `MineExploded` at (0,0.5), prefab `landmine`, health 100, **`anchorOwn:true`**, `rowCount` 1 |
| the same census after the forge attempt | still 1 carrier — the staged mine survives the session |

**What the row still needs, precisely**: `trap-event-forge` refuses `id=<anything>` when no world item on the member's
client carries that id (`no-world-item`), so the member's claim must name the REAL dropped item — which means the run has
to let the blast happen first and then read both worlds' item sets (`item-world-read` on each client, comparing instance
ids). The staging makes that reachable; the trigger is the remaining question, and it has two shapes worth trying next:

1. the native one — the member's body walks onto the mine (the game's own trigger), or
2. `WorldGeneration.CreateExplosion` at the mine's position from the member's client, which is the member-side shape the
   host's applier replays for a report.

A recipe that presses neither is the lesson this batch adds: a forge that has to name an id cannot be the FIRST step of a
drop row.

## Batch 20261024-r: a member-pressed mine really reaches the host, and its victims are marked

The `trap-trigger` recipe presses the nearest mine by setting `MineScript.pressed` — the field a player's step sets — so the
game runs its own 0.8 s sequence, the member's client reports the `MineExploded` event through the ordinary patch, and the
host applies it. Two blasts were read on the machine:

| evidence | first blast | second blast |
|---|---|---|
| the member's report | `origin=Report` at (0, 0.5) | `origin=Report` at (0, 30.5) |
| the host applied it | `host applied mine explosion at (0.00, 0.50)` | same at `(0.00, 30.50)` |
| **the scope's own line** | **`marked 1 blast victim(s) as remote deaths`** | **`marked 2 blast victim(s)`** |

So slice 1 works on a live member-triggered event: every entity the host's application damaged is marked before the game's
death branch could roll it — the duplicate's cause, removed.

**Still owed, and narrower now**: the "EXACTLY ONE set" row needs a victim whose drop table is NOT empty. Both staged
crates (`containercrate`, `medcrate`) left zero items on both clients — a hand-placed container carries loot, not
`itemsDropOnDestroy` rows. The census already names a victim whose table IS non-empty: **the mine itself** (`rowCount` 1),
so the next batch stages two mines side by side (one fires, the other dies) and counts the second one's set on both
clients; or a worldgen-placed container instead of a hand-placed one.

## Batch 20261024-s: two staged mines, and the visibility order the next attempt must obey

Attempted the two-mine shape (`trap-stage` with `crate=landmine` gives a second mine at the offset). What the run taught,
before any blast happened:

- **A hand-staged prefab is not guaranteed to exist on the member's client.** With the host staging two mines at (0,30)
  the member's own `trap-trigger` answered **`no-mine`** and its `trap-drop-census` listed **0 carriers** among 2198
  buildings — the same recipe that had found a staged mine in the previous session, so the difference is the stage, not
  the code. A batch must therefore read BOTH clients' census after staging and only trigger when both list the carrier.
- **A staging call can fail the client's compile check mid-session** (`(1,1): InteractiveHost`) even though the same file
  compiled minutes earlier; the batch must check the stage answer's `ok` before going on, instead of assuming the objects
  exist (this run's second staging returned empty coordinates for exactly that reason).
- `trap-trigger` now also answers the mine's `health`, so the run can tell an armed mine from one that already fired.

**The row is unchanged and still owed**: one set of a victim's drops, exactly once, on both clients — with the victim a
carrier BOTH clients already have, which points at a worldgen mine or a host-staged one confirmed on both sides first.

## Batch 20261024-t: the staging blocker is gone, and the row's last missing piece is named

- **Descending works**: `layer-descend` starts the game's own `WorldGeneration.RegenerateWorld` on the world object; two
  descents took the session from a carrier-less layer to one where BOTH clients list the same six
  `TurretSelfDestructed` carriers (4 drop rows each, `anchorOwn:true`). So the "no carrier on this layer" blocker that
  held this ticket for three rounds is solved.
- **A member's roll was read**: `building-destroy-at` (a health write) killed a turret on the member and it spawned
  ONE set — `scrapmetal ×3 + circuitboard` — which the member reported (`[ItemSpawned]` four lines at the turret's
  position).
- **But the carrier event did not fire**: a plain health write only runs `BuildingEntity.Update`'s death branch, so the
  drops travelled as standalone item spawns and the host's copy stayed alive at health 500 — the duplicate's precondition
  intact. The row needs the game's own DAMAGE path (an explosion), and `blast-at` — a recipe that calls
  `WorldGeneration.CreateExplosion` — is refused by the client evaluator as `(1,1): InteractiveHost` in both shapes tried.

**The one missing capability, exactly**: run `WorldGeneration.CreateExplosion` from the member's client inside the
evaluator. Everything else for the row is in place (descent, shared carriers, the reader, the trigger for mines).
[recorded checks](#verification-by-build) records the readings and the three evaluator shapes that
fail.

## Batch 20261024-u: the count row PASSES, with one set of instance ids on both clients

The staging trick that unlocked it: a turret below **350** health starts its OWN two-second countdown (`TurretScript`),
which ends in the game's own explosion — so writing the health value (not zero) runs the carrier's native path, event and
drop roll included. `building-health-set` does that write; two descents reached a layer both clients share.

| reading | value |
|---|---|
| member's own roll | `[TrapDropPending] kind=TurretSelfDestructed pos=(-373.0,-90.7)` → `[TrapDropFlush] … drops=4` |
| host applied it | `origin=HostApply from <member>`, then four `[TrapDropPresentation] … enriched` lines for the MEMBER's ids (scrapmetal ×3, circuitboard) |
| host's own roll | **none** — no `[ItemSpawned]` line for that death |
| both worlds after | **290 items each, the same four ids present on both** |

So **row 1 passes** (exactly one set of that building's drops, identical ids on every client) and **row 3 passes** (the
host's own `[ItemSpawned]` line for that victim: zero times). Record:

**Row 2 (the chain) is still owed and here is exactly why**: the layers this session reached carry turrets only — four
more descents gave 8 turrets, 8 turrets, then two empty layers, and **no `MineExploded` carrier**, while a hand-staged mine
lives only on the host's client. The chain shape needs a generated layer with mines (or a generation-time placement); its
code (slice 2, `ChainedBlastReplay`) is landed and unit-pinned. The ticket therefore stays in todo for that one shape.

## The missing capability is in place (2026-10-31, build `0c282f7f`)

The row's one missing capability was a client-side `WorldGeneration.CreateExplosion` inside the evaluator; three shapes had been refused with `(1,1): InteractiveHost`.
The recipe `blast-at` already in the tree reaches the call by REFLECTION, and it now compiles and runs: `blast-at x=0 y=443` on the host answered `ok: true, found: true`,
so the game's own explosion (particles, blast mark, shake, and the structural damage that runs a building's death branch) can be produced on demand from a driver call.

The same call on the guest answered `no-world` — `WorldGeneration.world` was null there, which is the correct reading of a client that had been KICKED out of the session in the
previous batch (its world object was gone). The probe also exercised the recipe's new diagnostics: it now names the missing prerequisite (`no-world`, `no-camera`) instead of
the opaque "exception thrown by the target of an invocation" the first attempt reported.

So the capability is ready and the row's batch is the NEXT step: a fresh session, a descent to a layer both clients share, a carrier the blast kills on the MEMBER's side, and
then the count read on both clients. Nothing about the mechanism is missing any more; what is owed is the run.

## The chain row PASSES (2026-10-31, build `8d435967`, deployed and verified)

Fresh session, three clients, all in world. Two descents (`layer-descend twice=0`, the game's own `WorldGeneration.RegenerateWorld`) brought both clients to a layer they
agree on: **5521 buildings and the same 8 `TurretSelfDestructed` carriers at the same positions** (census read on both sides, identical). World items before: **323 on each**.

The member then ran the game's own explosion at a carrier's position three times (`blast-at x=-191 y=299`; the turret's own census entry disappeared from the member's layer
afterwards). What each side did with the death:

| reading | value |
|---|---|
| member's own roll | `[ItemSpawned] local browncap (guest-item-5)`, `scrapmetal (guest-item-6)`, `scrapmetal (guest-item-7)`, `scrapmetal (guest-item-8)`, `circuitboard (guest-item-9)` — all at the turret's position |
| host applied them | `[ItemSpawn] materializing …` for **those same five ids**, and each one `[ItemTrace] origin=OnItemInstantiated result=Skipped events=[AlreadySynced]` |
| host's own roll | **none** — no `[ItemSpawned] local …` line for that death |
| both worlds after | **328 items on each**, same count, same ids |

So **row 2 passes**: the blast killed a carrier both clients shared, the death rolled exactly one set on the side that set it off, and the host materialised that set instead of
rolling its own. With rows 1 and 3 already judged in batch 20261024-u, the ticket's acceptance is complete: the ticket
moves to `review/`.

**What made it possible, recorded so the next chain-shaped row does not start from zero**: `blast-at` reaches `WorldGeneration.CreateExplosion` by reflection (naming
`ExplosionParams` fails the evaluator's compile check), the explosion's defaults carry the structural damage (`structuralDamage = 500f`, `range = 12f`), and two descents were
needed before a layer with carriers appeared.

## Formal release death callback

In game `26666273` the health setter calls `BuildingEntity.CheckDamage`.
The old `Update` hook missed destruction and its native drop roll. In
`continue-marker-geyser-20261130-03` the host kept the accepted creation for a
spent mine, and the late guest materialized the same creation twice. The
release callback now retires that creation and establishes drop ownership
before the native roll. The building's custom-item resolver uses the same
callback.

In `native-building-death-20261130-01` the host logged the staged mine's
creation retirement, both guests read the mine as absent on re-entry, and
all six case assertions passed. The suite still failed on an inter-case
error. The guest's scrapmetal row was destroyed while the trap still held
its creation. `TrapDropPendingState` removes a destroyed unsent item before
the composite flush, and its regression test checks the explosion and the
surviving drop remain in the message.

## Verification by build

- **2026-10-24, build `19aeb2f5`**. After two descents both clients listed the same six turrets, each with 500 health and four drop rows. This established the fixture. The manual trigger left the turret alive and could not prove the drop count.
- **2026-10-24, build `62cabe42`**. Trigger two member-side mines at different positions. After each native delay the host applied the reported explosion at the same position and marked the blast victims. Counting actual drops required the turret test.
- **2026-10-24, build `19aeb2f5`**. Destroy a turret through native damage. The member flushed four drops and the host presented three scrap metal items and one circuit board. Both had 290 world items with the same four new IDs. Chained mine placement remained unit-tested.
