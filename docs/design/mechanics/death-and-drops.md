# Death, drops and revival

What happens to a player who dies, what they leave behind, and how they come back.

## What the player does

Dies — to a wound, a blast, a trap, an enemy — drops what they carried, and later is revived by a teammate or returns as
a spectator. The player expects the party's shared world to see the death and the drops, the body to stay where it fell,
and the items to keep their identity and their state.

## What the game itself does

The game kills the body, runs its own death handling, drops the carried items into the world and leaves a corpse the
medical view can act on. A revive is the game's own revival of that body.

## Rules and states

- A death does not duplicate or destroy an item's identity: what the dead body dropped is the same item, with the same
  instance identity and state, that the party can pick up.
- Drops are world facts: the host owns them, every client shows them, and a member who joins or re-enters sees them.
- **Each moving sample corrects the guest once.** The host sends motion at an adaptive rate.
  `ItemFollowDecision` and `ItemPositionFollow` apply the initial pose when the copy starts moving.
  Each new sample updates velocity and corrects large position errors. Between packets, local physics
  carries the object forward. A fast arrow may travel several cells in that time. Reusing the old
  position every frame would pull it back through the same player.
- **The thrower sees one release.** The guest starts a fast throw immediately with ground collisions
  enabled. The returning drop must match the origin and velocity of that release. It acknowledges the
  throw once. A recent sample on the same path behind the local copy cannot restart its flight.
  A change in direction, a stop, excessive drift or the end of the prediction window hands control
  back to the stream. Other guests begin from the host's first sample.
- Once the host reports rest, the guest closes both the position and rotation gaps from its last
  displayed pose. Its local physics cannot support one item on another, so starting each correction
  from the local collision result can leave a bag permanently inside another item. A spinning item
  with a stationary centre keeps its angular velocity without falling through the pile. Local translation resumes when the
  host reports movement. See the [pile replay](../../evidence/acceptance/private-playtest-20261217.md#ground-items).
- **A freshly dropped item is protected from the keyframe it predates.** `src/CasualtiesUnknownOnline.GameAdapter/Items/DropProtectionGuard.cs`
  names the loop it prevents: "a fresh item registered AFTER the periodic keyframe was generated is not in it yet — the
  reconcile must not kill it, or the kill → destroy report → table delete → next-keyframe-misses → kill loop eats it forever
  ('an item disappears')". The guard is marked by the report side, consulted by the reconcile and pruned by the follow, and it
  exists because the short window "is not enough for one family: a GUEST's block-break drops exist only on this side until the
  host answers the break report that carries them, and the re-report fallback's window (5 s at its densest, 60 s steady) is far
  longer".
- **A building's death rolls its drops on the world's own terms.** `BuildingEntity.Update` (`BuildingEntity.cs:74-90`): each
  entry drops when "`Random.Range(0f, 1f) < itemDrop.chance * this.dropChanceMultiplier`", is thrown with
  `Random.Range(-7f, 7f)` horizontal velocity, gets `SetCondition(Random.Range(conditionMin, conditionMax))`, and is marked
  `FreshItemDrop` when the player is within `8f` — so a death's drops are rolled once, are not all-or-nothing, and the
  "fresh" mark is the game's own.
- **A dropped item is THROWN: it inherits the body's motion.** `Body.DropItem(item)` (`Body.cs:2500-2520`) sets
  `item.rb.simulated = true`, copies the body's `rb.velocity`, zeroes angular velocity and unparents before the item exists in
  the world — which is why a drop's first positions agree between clients and why a drop carries the body's momentum rather
  than appearing at rest.
- The body stays where it died and is still a treatment target until it is revived or despawned; a dead body cannot
  consume anything.
- Revival restores the body the game's own revival restores; the reviving player spends what the game charges them.
- **A fresh joiner sees the drops that already exist.** Entering a world where the party has already broken something must
  show the same drops, not an empty world: the accepted reading joined a fresh member AFTER the host broke a support cell
  (`blockBefore=2, blockAfter=0`, `item-world-read` 0 → **5**) and the fresh guest answered **5 items with the identical set
  the host holds** — `blobflesh` plus four `stonefruitclosed`, compared as sorted ids.
- **A drop is created ONCE, and a second report at the same spot keeps its own object.** A dug tree or a world-spawned item
  must not appear twice on a client's tree, and two reports at one position are adopted by a named TIE-BREAK rather than one
  consuming the other: the accepted reading is that "the adopt tie-break is a named rule" and the row that failed now
  "passes 2/2".
- A death that happens only on the host's side (a host-only cause, a host-side blast) must still produce the same drops
  for the party, because the drops are part of the death.

## Refusals

| Condition | The player reads |
|---|---|
| treating a dead body | `refusal.patient_is_dead` |
| feeding a dead body | `refusal.patient_is_dead` |
| reviving without the means | the game's own condition, no CUO line |

## Who judges

The body's death is the body owner's fact, reported to the host; the host applies it and owns the resulting world state
(the corpse and the drops). A revive is executed by the body's own client, admitted by the host.

## What travels

The death, the body's state as a corpse, the dropped items with their identity and state, and the revival.

## What the player sees and hears

The party sees the body fall and the dropped items land, with the game's own death and drop sounds; a dead player sees the
death screen and may follow the party as a spectator.

- **Both players can press a mine.** The first contact plays the native warning locally. The host checks the live
  instance in that cell and shares the press with the other players. Each copy sets its native latch once.
  The host alone runs the timer and destruction callback. A chained death is a separate host event with its own
  drop roll. A member that reported the first contact still receives the outcome. Members play the local effects
  even when the building has already disappeared. A checkpoint silently consumes the mine without another event.

## Records

`../../architecture/surfaces.md` (cross-player use row and world overlays row), decisions 156 (ownership consistency and
death preservation) and 161 (accept-first only for what the host can represent). Accepted:
`done/entity-destruction-drop-guest-fresh-state-loss.md` for the boundary rule. Open:
`../../backlog/done/host-blast-rolls-a-second-drop-set.md`.

## Gaps

- The host-only-death drop path's acceptance row is still blocked on a staged carrier; the ticket carries the measured
  evidence and the missing capability.
- What a corpse blocks (collision, interaction) and for how long is the game's own rule and is not recorded here yet.
