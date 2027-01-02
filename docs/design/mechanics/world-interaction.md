# World interaction: hitting, breaking and damaging the world

What a player does to the world around them — mining a block, chipping it, setting something off — and how that reaches
the party.

## What the player does

Hits a block repeatedly. Cracks appear as its accumulated damage rises; at the threshold the block breaks, drops what it
carried, and disappears for everyone. A block that is half-damaged keeps its cracks, so a player can leave a hole started
and finish it later.

## What the game itself does

The game keeps ONE live list of blocks that carry partial damage — its own `WorldGeneration.world.blockDamages` — with a
capacity of 128 entries and an eviction policy: when it is full it evicts the OLDEST entry and keeps the newest. Eviction
is not a silent forget: the accepted record states that the evicted entry's `damage` is set to `1E+10f` and `UpdateSprite()`
runs first, and the damage component routes `damage/health >= 1f` to `Object.Destroy(spr.gameObject)` — so "the cell's
crack sprite is destroyed and its accumulated damage restarts from zero on the next hit".

The list also holds damage CUO never observed: the direct `DamageBlock(Vector2Int)` callers — "footstep crushing, the spider
burrow — are not hooked".

A hit that deals zero damage can still create a native table entry at the first crack stage. Save restore and join
snapshots retain that entry on a surviving block, including its position in the eviction order.

The host reads the material for each crack from the live grid. Air and out-of-bounds cells have
no surviving block. On Continue or entry, the receiver checks the cell, material, health, damage
and list capacity before repairing a generated tile and setting its absolute damage. This runs
silently and never rolls drops. An answer with both material and damage zero clears the crack.
Only a host snapshot can supply material. A guest reports its own damage contribution.

The solo player owns terrain changes between Continue and opening a lobby. Direct air writes
clear the native crack even in this interval. Block and crack snapshots carry the run and layer.
While a local break or placement awaits its answer, both snapshots skip that cell. The live
confirmation or correction resolves it. If the material already matches, the reply leaves the
chunk and any subsequent mining damage alone. A different material still replaces the local
one. See [the probe crossing check](../../backlog/done/restored-world-hitches.md#terrain-cost).
A layer change or restore clears member comparison data.

## Rules and states

- **One table, not two.** An earlier CUO registry kept a second list of the same cells with a different capacity and the
  opposite eviction policy, so "past 128 live damaged cells the two tables held DIFFERENT cells: the game kept the newest
  128, CUO kept the first 256 it was told about". The user's decision on it was "option 1 — align to the game's own policy …
  and do it by REMOVING the second table", chosen because "giving the registry the game's cap and the game's eviction would
  have left two copies of one set with a hand-maintained agreement between them".
- Capacity, eviction, enumeration order and damage written by the unhooked callers therefore all follow from the game's own
  table.
- A late joiner receives the host's cells IN THE GAME'S ORDER, not a dictionary's: the earlier snapshot's order "was not the
  game's order at all", and a receiver that applied rows until its own cap refused them held "a different set from the
  host's newest-128 in almost every case".
- **Cactus contact follows the game's cooldown.** The adapter excludes remote render bodies before native
  collision handling. A drop in cactus health triggers one silent building damage report for the observed
  loss and one sound event. Continued contact during the cooldown produces neither.
- **Stalactites enter play with the generated layout.** During multiplayer generation, including the fade
  on Continue, `StalactiteDropper.OnCollisionEnter2D` cannot drop or shatter a spike before layout capture.
  Native collisions resume when generation finishes. Solo collisions and the live drop trigger are unchanged.
  `TrapStalactitePatch` records the original ceiling mount at `Drop`, before gravity moves the body. Layout and
  replay match that cell through `GeneratedBuildingMount.PositionOf`, even on solo Continue. A fallen spike
  cannot stand in for a missing neighbour, and a second drop on the same spike is a no-op.
- **A trap has five phases, and the kernel records the TRANSITIONS rather than owning the mechanism.**
  `src/CasualtiesUnknownOnline.GameState/Domains/WorldEntities/TrapPhase.cs` declares `Armed = 1`, `Warning = 2`,
  `Triggered = 3`, `Cooldown = 4`, `Disabled = 5`, and its own summary says "the kernel records observed transitions; the game
  adapter remains the source of the actual native transition" — so a phase the party sees is a reported fact, never a CUO
  simulation of the trap.
- A block drop or a building drop destroyed before the break is sent never enters the shared world.
  `BlockBreakPendingState.TryDiscardDrop` removes only that instance. The broken cell, the other drops and
  their order still travel. See the [fifth-layer trace](../../evidence/acceptance/private-playtest-20261217.md#ground-items).
- **First writer wins.** Two players breaking the same cell do not both get it: the host accepts the first report and
  refuses the second, and the acceptance reading is "two senders broke one cell in both orders and once concurrently; the
  host refused the second report".
- **The world grid is simulated by the host ALONE, and the reason is determinism.**
  `GameAdapter/Patches/FluidSimulationPatch.cs`: in a session "the host simulates the world grid ALONE (FluidSimulationAuthority
  — a multi-member pass over every member's viewport, so the water flows around the guests too), the guests render the streamed
  regions and never simulate (a per-side step would consume the PUBLIC random stream differently on each side and drift
  forever). Solo (no session): the original per-side step runs unchanged."
  During a networked transition the generator owns the grid through the native modifier draw and spawn cleanup.
  The host starts life-pod pumps, oil pipes and dripping crystals only when the world is live.
  Container filling, the trader's render-time drain, simulation, viewport updates, pushes and drinking
  reports wait for the same boundary. Each layer starts with fresh viewport baselines.
  A returning member receives a full region once their position is available in the world.
- **An earthquake is a timed world event with the game's own numbers.** `WorldGeneration.cs:241` starts with
  `earthquakeDelay = Random.Range(240f, 1000f)`; after one fires the next delay is
  `Random.Range(600f, 1750f) * GetRunSettingFloat("timebetweenearthquakes")` and the quake lasts `Random.Range(3f, 25f)`; while it
  runs the camera shakes by `intensity * 20f` and every body is pushed by `Random.insideUnitCircle * intensity * 10f`. The
  intensity itself moves toward a target rather than jumping, which is why a quake is felt as a ramp.
- **The mechanisms are the game's own, with their own triggers.** `MineScript.cs:31-40` arms when a body touches it and
  detonates after `0.8f` s (or on destruction below `0.5f` health), `BounceShroom.cs:24` throws a limb upward by
  `Random.Range(50f, 70f)` with a `0.5f`-per-second recharge, and `JumpPadScript.cs:35-44` sets the limb's vertical velocity to
  `65f` and pushes a rigid body with `AddForce(Vector2.up * 350f)`. `GeyserScript.cs:30-60` erupts on its own timer and writes
  its liquid into the fluid grid at `y + Random.Range(0, 10)`, which is why a geyser's product is world state rather than an
  item spawn. Only the fluid authority writes the result. An offset outside the array produces
  no cell change. Each client keeps the native activation, shake and random draw.
- **One activation starts one cooldown.** On build `27388784` a coil and an electric crystal each
  wait 30 seconds before the next shock. The coil stops its particles, the crystal keeps its Tesla
  effect. Each live coil runs its native cooldown once per frame while rendered or near a remote
  player. A limb launch and a loose object both start the jump pad's 15-second blink. Only the
  limb launch shakes the camera. The host simulates the loose object's motion. A fence's
  10-second cooldown gates the sound while each limb still receives its own injury.
  Cactus spines and the half-second touch interval stay local. Both copies lose 10 building health
  per hit. See the [contact checks](../../backlog/done/retail-multiplayer-audit.md#retail-contacts).
- **An interactable's reach is the object's own data.** `UsableObject` (`UsableObject.cs:24-27`) carries `rangeMultiplier`
  (default `1f`) beside its localisation flag, so a use distance is read from the object rather than assumed by the client.
- **An open belongs to one container.** The opener completes the native interaction and rolls the drops.
  The host checks the run and layer and resolves the live openable by its creation key or original prefab
  and placement. It checks the native drop table and commits the first open and all its new item IDs
  together. That open replaces prior damage. A competing roll loses only its uncommitted IDs.
  Guest replay suppresses a second drop roll and can
  wait for the matching building to start. A reconnect keeps both kinds of identity. Continue restores
  generated placements only, since runtime creations last for the session.
- **A keypad's code is generated per pad, so it is world state.** `KeypadMinigame.GenerateCode()` picks
  `Random.Range(6, 13)` digits, each `Random.Range(0, 10)` — which is why CUO carries a pad's code as a fact rather than letting
  each client roll one.
- **A break and its drops are ONE message, so they get one verdict.** `BlockDamagedMsg` carries the drops when the damage
  broke the block, "the break and its drops are ONE message, so the host's arbitration gives them one verdict:
  first-writer-wins (the accepted report's drops register and materialize everywhere; the rejected report's drops are rolled
  back on the breaker via `ItemReject`)". A drop "the destroyed block's own table cannot produce is refused ON ITS OWN while
  the rest of the set is relayed", because "the drops are the breaker's local roll, the host cannot re-derive that roll (its
  randomness is the process-global unseeded `UnityEngine.Random`)".
- **A break clears the stale crack entry.** A direct `SetBlock(0)` path must clear the game's stale `BlockDamage` entry and
  its sprite, or the host keeps "ghost fragments" of a block the member already mined — the accepted note for that defect is
  "direct `SetBlock(0)` paths now clear the game's stale `BlockDamage` entry/sprite".
- **Partial damage is accounted PER SENDER.** Each arrival carries its sender's cumulative contribution and the host merges
  per sender, so an absolute report and a live delta cannot double-count the same hit: the landing record's words are
  "partial damage is accounted PER SENDER on the host, every arrival carries its sender's cumulative contribution".
- **Partial damage is kept absolutely and merged per cell.** The member holds each reported cell's ABSOLUTE damage, the
  fallback re-reports the outstanding set, and the host merges per cell and answers every reported cell authoritatively: "a
  zero answer clears a row this host's own cap/range rules refused", and the accepted reading is that "the swallowed
  re-report healed on the steady 60 s step, two senders summed to 2 (never the maximu…)".
- **A destruction report's drops are BOUNDED by the destroyed thing's own table, never re-rolled.**
  `src/CasualtiesUnknownOnline.Runtime/Session/World/DropBoundPolicy.cs` states why the weaker check is the correct one: the
  game rolls drops with `UnityEngine.Random` inside `WorldGeneration.DamageBlock` and `BuildingEntity.Update` — "a
  process-global, UNSEEDED stream that everything else in that process advances (sky colour, footsteps, world generation,
  earthquakes). The host cannot know where the reporter's stream stood, so which item, how many and which condition a
  legitimate roll produced cannot be re-derived. A check that re-rolled would refuse ordinary play." The bound is therefore
  "the report must lie inside the destroyed thing's own table", the rule is one-sided ("a MISSING drop is the reporter's own
  loss and is never refused, while an ADDED one is the injection this exists to stop"), and both message shapes — a block
  break's drops and the building-death drops that ride the same report — go through one rule rather than two matchers.
- **Support loss belongs to the side that broke the block.** In 1.0.2, `WorldGeneration.SetBlock` invokes
  `ChunkUpdated` synchronously (`WorldGeneration.cs:774-779,1583-1599,1757-1761`). Its `CheckSeating` callback
  sets health to zero and rolls drops before the write returns (`BuildingEntity.cs:16-22,80-155,183-189`).
  The host reads the supported buildings' drop tables before applying a reported air write. A live replay
  shows the break once. A block snapshot restores the result silently. Partial damage leaves future local
  drops eligible. The `machine-continue` case compares ground identities before and after restoring the layer.
- **The world-entity table keeps five kinds of facts.** `src/CasualtiesUnknownOnline.GameState/Domains/WorldEntities/WorldEntityState.cs`
  is an immutable snapshot of four fact lists plus placed native structures for the current layer. Those facts are trap
  consumptions, building-entity health, opened entities and trap states. A structure fact lets Continue reconstruct authored building children after the old
  runtime instances are discarded during layer regeneration. It does not preserve an entity across layers. A
  trap's one-shot consumption is the shape `TrapConsumptionFact` (position, an opaque kind, kind-specific `Extra`, and the
  trigger time). Within one run and layer the first consumption wins for each kind and address.
  A retransmission cannot replace its time or payload. Chargers, cave tick nests and bear traps
  use exact mounts so two placements in one cell remain independent.
- **A cleared path stays clear.** An expired nest satisfies a hatching record. Remove any regenerated
  copy silently. A bear trap stays spent after it opens. Restore only the final pose, with no sound,
  shake, damage or limb attachment. An empty support block or a destruction record for that exact
  bear trap explains an absent clamp. A missing supported trap still needs repair. Layout alignment
  checks the exact point, binds the support and applies the recorded pose on creation.
- **Scrap is a payment, not a one-shot trigger.** In `reversing/release-1.0.2/Assembly-CSharp/ScrapEaterScript.cs:16,21-39,45-48`,
  `FindByIdThorough` picks one `scrapmetal` from the local body or a carried container (`Body.cs:589-633,670-682`). The
  game adds its entire condition, consumes the piece even on overpayment, and rounds only the displayed percentage.
  At the native target (normally 1.5) the machine and reinforced doors within two metres become background and a beep
  plays. In co-op the host commits the precise amount and item debit together. Rejoin and Continue restore the amount
  and doors silently. Only the exact mount or runtime creation key identifies a machine; percentages are display only.
- **Placing a block is heard too.** A placed block's own sound reaches the others, not only the placer: the accepted record
  closes the case where "the host's … block place sound" was not synced to the guest.
- **The party hears the hits and the break.** A block's hit and break sounds are replayed to the others as they happen; the accepted reading judged "five hits, the break, the reverse direction, the third peer and the two-player cell" for that family.- **The fallback's first resend is a flat 60 s.** A pending report that has not been acknowledged is re-sent on a fixed cadence, and the accepted measurement is precise: "entry-phase re-report 5.04 s, the acknowledged control 57 ms with no duplicate, the steady re-report 60.06 s", with the runtime-entity and backwards-clock cases pinned by named tests.
- **A member's mutation is re-reported.** A world-block change a member made is re-reported periodically rather than kept alive by one message, so a swallowed report heals: the accepted live reading blacked out the host's inbound, the guest broke a cell, and after the blackout ended the host still read the old value at +12 s and **`0` at +67 s** — "the swallowed report healed by the fallback re-report".- The re-report ticket's own state note is the corpus's example of a superseded reference: it says "CUO's own partial-damage registry was DELETED (`done/block-damage-table-capacity-alignment.md`)" and that "references to `BlockDamageRegistry.cs` below are historical" — the later decision is the current design, and this page follows it.- A long run may lose mining progress on its oldest half-damaged cells — that is the game's own eviction, not a CUO defect,
  and the corpus records it so a reader does not mistake it for one.

## Command edits

The host checks a command's layer, tile binding, inclusive source and destination
bounds and change-table capacity before writing. An edit spans at most 4,096
cells. A clone snapshots its source before writing a potentially overlapping
destination. These operations copy tile values. Native support and damage
handling still apply when the foreground changes.

Every replicated edit identifies a column, row and plane. A foreground edit
goes through the game's block setter. Decorative edits use a tinted tilemap
under the foreground, attached to the native chunk without a collider.
Clearing the decoration reveals the original backdrop. Only the foreground
participates in mining reports. Both planes share the layer's reliable
`WorldBlockState` channel, reconnect table, save cut and restore path.

### Fixed buildings and wrecks

A named, stationary building keeps its prefab and exact mount for damage
and restoration. This also covers wall lights whose pivot can return a
terrain collider. Runtime creation keys take precedence at the same point.
An accepted removal is terminal for that identity. A pending member-side
health write applies as soon as the corresponding object starts.

Every client places the spent high-powered pod on arrival at the ascent.
This single shared wreck belongs to the layer. Only the successful rider
creates the ordinary broken drill pod, which still needs its runtime report.

### Explosion commands

The host resolves the issuer's coordinates and runs the native action once.
Only a successful action produces a reliable, layer-scoped effect for
in-world members. A receiver plays the same global explosion cue, shows the
mark and particles at the resolved point and uses its own body and cover
for the injury test. The effect has no command receipt or persistent
replay. Blocks, buildings and loose items keep their usual state channels.

## Noclip

While flying, the native console moves the local body. Releasing movement
holds that position even when the player loses consciousness. The root and
limbs have no independent fall, impact velocity or wind loop. Recovery uses
the body's usual ability to stand. Leaving flight restores contact at the
current position, with limb simulation for a free ragdoll. An existing
carrier retains control of a passenger.

The player stream marks flight so that the host can leave that player out
of enemy and turret targeting. An ordinary teammate remains a valid target
even when the host flies. With no target, attacks must not fall back to the
host. Local contact checks also exclude flying players from sonic blasts,
grabbing plants, explosion impacts and the cargo insertion trigger. Flight
does not heal wounds or prevent existing conditions from progressing.

## Refusals

| Condition | The player reads |
|---|---|
| a break report for a cell another player already broke | the second report is refused by the host; the cell is already gone |
| a damage report for a cell beyond the cap | the game's own eviction applies; nothing is refused to the player |
| two players trigger the same one-shot mechanism | only the winning event creates shared drops; the other player discards uncommitted copies |
| the kernel refuses a live mechanism batch or the local send fails | no shared event; uncommitted local drops are removed without touching items the kernel already owns |
| the scrap is missing, spent or held by another player, or the machine is already paid | no debit, gauge change or beep; a competing finisher keeps their scrap |

## Who judges

The host owns the world's damage and its table. A member's hit is a REPORT: the host checks it against the cell's state it
holds and accepts the first writer for a cell. A late joiner is given the host's cells rather than deriving them.

**The host publishes a live mechanism event only on acceptance.** A local trigger and a guest report both require
the kernel to accept the whole batch: consumption, phase, any observed building health and bounded drops. For a
guest report the host applies ordinary mechanisms only after acceptance. A visual-only report such as a jump pad
needs no batch and still reaches the other players. The triggering player does not receive a second copy.

For destructive triggers the host checks the run and layer, pending local triggers, consumption, phase and item IDs
before applying the event to observe building health and drop bounds. A pending trigger reserves its kind and cell.
Crystal effects use the exact placement after the native height correction and before animation.
The live pose supplies the drop and blast origin. Checkpoints keep the placement even when the
two clients animate differently or neighbouring crystals occupy the same cell.
When a layout repair is needed, group crystal event rows by prefab and exact mount. A single
native effect can supply two events. Restore missing effects through the game's factories on
one body and keep matching effects intact. Never roll the generation table again. A spent
mimic remains usable as a crystal but cannot laugh or spawn enemies again. A broken crystal
leaves an empty site. When the host directly removes a runtime building outside the damage
path, retire its exact creation record before the next repair. Delayed destruction of an old
copy cannot retire its replacement.
The host admits the first healing or shy contact at a mount. Only the winning player runs the
native healing routine. For a guest winner the host moves blood volume a tenth of the way to
100 and lowers each limb's bleed by ten, with a floor of zero. A native clamp from a negative
bleed back to zero cannot trigger an injury report. The host reads the first eligible Ground collider for a
shy swap, including a self match. A miss consumes the latch without a sound. A match records
both final poses and both mounts, so a later restore can still place a surviving partner. No
restore repeats a heal, flash, laugh or camera shake. Kinetic launch velocity belongs to the
touching body. The other copies play the bounce and follow the native four-second cooldown.
Proximity matches a drop to the nearest pending trigger in the same generation.
Only the committed batch supplies items and their initial motion. Live relays carry the effect without drops, so a
delayed effect cannot recreate a picked-up item. A guest that already triggered the same one-shot skips the live effect.

**The radiation line is world state, and a guest may not activate it on its own.** `RadiationLineSync.cs`: the game's
`RadiationLine` advances `timeGone` and applies local-body effects on every side, "but the line itself is world state: its
`active` flag and `timeGone` descent must be the same on all sides for late joiners and for guests whose layer timer or body
consciousness differs from the host's". So the host "broadcasts the absolute state while the line is active (short interval so
the local per-frame presentation stays smooth yet re-aligns)", guests keep running their local `Update` between resends
("that path also drives the local body's radiation effects"), and "their own independent activation is suppressed".

**Radiation sickness is a compounding condition with its own curve and its own per-minute rolls.**
`Body.HandleRadiationSickness` (`Body.cs:2890-2930`): while `radiationSickness > 0f` the body's sickness climbs toward
`radiationSickness * 0.4f`, brain health drains at `dt * radiationSickness * 0.0003f`, above `30f` every limb's skin is pushed
down to `100f - radiationSickness * 0.5f`, above `10f` blood volume drains at `dt * radiationSickness * 0.00025f`, and thirst
always drains at `dt * radiationSickness * 0.0002f`. Once a minute (`Body.cs:3430-3445`) it also ROLLS consequences: above `30f`
a random limb can be infected (`Random.value < radiationSickness * 0.0025f * infections…`, floor `10f` infection) and internal
bleeding can start (`Random.value < radiationSickness * 0.007f`, adding `Random.value * radiationSickness * 0.75f`). A CUO
radiation rule that drains one number is not this mechanic.

**A rolled initial condition is the host's roll, not each side's.** `GeyserStateSync.cs`: `GeyserScript.Start` rolls a
geyser's liquid type "from the PUBLIC random stream (`GeyserScript.cs:12`) — NOT the isolated generation stream … so every
side's copy can roll a different type". The host's roll is the authority "captured once the generation completed and broadcast
on world entry (like the keypad codes)", the 60 s cycle "re-sends the FULL current set (re-enumerated every time — idempotent
same-value SetValue on the guest side; covers the lazy P2P session's ~30 s swallow window)", and a RUNTIME-created geyser
carries its type in the creation message instead.

**Temperature is a slow drift plus event heat, and the layer's cold is that drift running downhill.**
`Body.cs:423` moves `temperature += Time.deltaTime * 0.015f` on its own, an attack adds `0.125f * cooldown`, a climb `0.045f`
and a swim `0.036f`; the difference from normal then feeds three separate terms at `3f`, `2f` and `0.5f` (thirst rate, movement,
and the food/temperature curve). So "the layer is cold" is not a status effect in this game — it is a value that drifts and is
read by the same multipliers movement already uses.

**In co-op the line also starts for the stragglers, and that is CUO's extension of a native rule.**
`Runtime/Session/EntitySync/RadiationStragglerPolicy.cs`: "the vanilla game starts its line from the single-player layer timer
(`WorldGeneration.cs:859-863`); in a co-op session that would only reflect the host's own progress. This policy is the
multiplayer extension: once at least one living player has reached the layer bottom and another living player is still above
it, the host activates the line so the stragglers feel the same radiation pressure the original mechanic applies." The line is
one-way in the game ("it stays active until the layer is regenerated"), so the policy only decides when to ACTIVATE it, and
"no new per-player pressure message is needed" because each player's own `RadiationLine.Update` already applies the effects.

**A blood splat is a world decoration with a lifetime, not a body fact.** `GroundBlood.CheckGround()` destroys the decal when
the block under it is air (`WorldGeneration.world.GetBlock(position) == 0`), and its `OnDestroy` re-registers it with its
chunk — which is why CUO carries a world-blood spawn as a WORLD message and not as part of a character snapshot.
The [optional blood appearance](../../backlog/done/casualtiescraft-integration.md#blood-appearance)
is fixed when a stain lands. A later transfusion does not recolor the floor or wall.

## What travels

Damage reports from the client that hit the block, the host's table rows (with the game's own order) to a joining client,
and a break's drop.

A scrap request names the current generation, exact generated mount or runtime creation key, and `EntityEventMsg.ScrapItemId`
(tag 10). Only the host reads the item's condition. `WireEvent.TrapPaidAmount` (tag 30) travels with the item consumption
in a single batch; `WireTrapState.PaidAmount` (tag 6) preserves the total in checkpoints. Only generated mounts also
survive Continue: runtime creations belong to the active session. The consumed scrap remains spent in both cases.

A first use of scrap or a battery can precede the scheduled carried-inventory report. `CarriedInventoryReporter.EnsureRegistered`
checks the local kernel first. When the row is missing, a guest sends the current carried set before the intent on the same
reliable channel. The host adds only missing rows for its own selected item and direct parent. An intent alone never creates an item.

## What the player sees and hears

Cracks that deepen with damage, the block breaking with its own sound and drop, and the same holes for every player.

- **Accepted drops share their identities.** The [three-client case](../../backlog/done/trap-destruction-drop-quantity-desync.md)
  records "the same drop ids on host, guest and the third client". A rejected batch cannot drive a new drop's presentation.

## The layer's hazards

A hazard the layer imposes is the host's, and every client shows the same one: the radiation line descends at the HOST's rate between resends rather than at each client's own ("The radiation line descends at each client's own rate between the host's resends", fixed and read on the machine: with the member unconscious and the host conscious both lines advanced together, "delta 6.142 vs 6.174 over the same window" instead of the member's own `0.3` units/s), and the line stops above the layer floor leaving a shared margin rather than pinning to the floor.

## Records

Accepted: `../../backlog/done/block-break-first-writer-wins.md` (the dual-side reading), `done/block-damage-table-capacity-alignment.md`
(the one-table decision), `done/block-break-log-names-the-wrong-shape.md` (the diagnostic line that names which shape ran).

`EntityEventChannel.SendEntityEvent` and `TrapEventRelay.TryRelay` publish only accepted batches.
`EntityEventSimulationRelayTests` exercises both paths with real kernel decisions and simulated native effects.
`EntityDropPresentationContractTests` checks all three item projections with a missing visual relay and duplicate delivery.

`src/CasualtiesUnknownOnline.Runtime/Session/World/TrapStateRegistry.cs` requires
`RequiredCarriedItem = (actor, ScrapPayment.Material)` on the same revision used to calculate the contribution.
The [scrap payment checks](../../backlog/done/scrap-eater-payment.md) cover competing payments, reconnect and Continue.

## Gaps

- Rejection is not a native rollback. The triggering player's local action has already run. For destructive reports the
  host must also apply the effect first to observe building health and the actual drop tables
  (`src/CasualtiesUnknownOnline.GameAdapter/World/EntityEventSync.cs`, `TrapBuildingHealthScope.Begin`). Neither those
  effects nor independent terrain or damage messages already sent are undone. A refusal can retire uncommitted items
  only if it reaches the reporter. Stale reports receive no item refusal in the new layer.
  See [saves and recovery](../cross-cutting/saves-and-recovery.md) for restore.
- The exact bound on a damage report, and what a client does with a refused one, is not recorded here yet.
