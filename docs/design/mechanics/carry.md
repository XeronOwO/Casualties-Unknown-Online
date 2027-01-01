# Carry: picking a player up and putting them down

Carrying a teammate on your back, and being carried.

## What the player does

Asks the game to carry a teammate (or be carried), lifts them, walks with them and puts them down. The player expects the
carried body to ride along, to sit in the ride pose, and to stop being carried when the carrier is no longer able to carry
— not to keep hanging in the air or to drop into an unrelated animation.

## What the game itself does

Carrying is the game's own carry relation between two bodies; the carried body is carried by a live carrier and both
bodies' presentation follows from that relation.

## Rules and states

- **The relation itself is a durable kernel fact, one carrier and one carried.**
  `src/CasualtiesUnknownOnline.GameState/Domains/Players/PlayerState.cs` holds the pair — `CarrierOfSteamId` and
  `CarriedBySteamId` — beside `Alive`, `Conscious`, the limb latches, the body latches and the skills, and its own summary
  states the split the design depends on: "high-frequency movement fields remain a stream; only durable terminal status
  belongs here, including the cross-player carry relation (one carrier / one carried)". Because it is durable, it rides the
  checkpoint, the wire and the save like the other player facts.
- A carry relation requires a LIVE carrier: a carrier who dies, is knocked down or leaves the world ends the relation, and
  the carried body is put down rather than left attached.
- The carried body rides in the ride presentation. The accepted record fixes the whole family: "The rider's own client
  never publishes `Sitting=true` while carried", "the carrier-side rider clone is marked as a carried rider and never
  replays the native sit clips from the entity stream", "a body that was already in `ExperimentSit`/`ArmsSit` when carry
  began is actively returned to the `Grounded`/ride presentation instead of lingering", and "the carried-ride `idleTime` is
  held at zero every frame, so the native sit condition cannot" fire.
- The carry is a body pose fact, not a seating: being carried never turns into the native idle-sit behaviour no matter how
  long the rider is without input.
- The sender and the local carrier use the same posture for the back attachment. A crouch key takes effect
  immediately. The native body can also crouch under a low ceiling after the camera reads input. A body
  at least halfway into that pose stays crouched for presentation until it rises. Climbing takes precedence.
- Place the rider behind the carrier's shoulders, facing the same way. In open ground the horizontal
  separation is 1.25 units and the lift is 1.45. A crouch lowers these to 1 and 0.75. Under a low ceiling
  reduce the lift first. A wall behind the character takes priority over visual separation and uses the
  compact attachment. Keep the local and remote placement paths together. The rider releases at the last
  attachment with no residual impact velocity.
- **The carrier places the passenger.** A local carrier uses a mount with neutral scale.
  An observer uses the carrier's rendered position. Both apply the same clearance check.
  Each unconscious rider's limb offsets come from the root and facing in the same packet.
  Apply them parent first at the current mount, including on a turn between packets. Using
  an interpolated passenger root with the latest world-space limbs deforms a moving body.
  A free ragdoll retains its world-space poses. The drift readings remain independent of
  placement and retain the entire reporting window across a release.
- **Voluntary release requires an awake rider.** The rider gets one fitted control at the
  bottom of the screen. Recheck the carrier and the rider's ability to act at selection.
  The host checks the relation, vital signs and live body state before accepting a request.
  A rescuer can put the passenger down even when the passenger cannot act.
- **A falling carrier lets go.** The carrier's own native ragdoll clears `standing` even while
  conscious. Ask the host for the regular dismount on that transition. A jump retains `standing`.
  Observers may request the same release for known death or unconsciousness. Changing collision
  mode while mounted must leave the rider's root unsimulated until both riding and flight end.
- **The carrier cannot sit while carrying.** The carrier-side half of the same family was its own defect: "while the guest
  carries the host on their back, the guest (carrier) is still able to sit on the ground".
- **Riders keep their own physiology.** A conscious rider runs the normal body update with movement
  input suppressed. The local body continues its vital signs, limb updates and recovery during sleep or
  unconsciousness. The carrier controls position. Neither the rider nor its limbs simulate a separate fall.
- **Starting a nap on a teammate needs host permission.** The rule defaults to off. A carrier can still
  rescue a sleeping or injured teammate. Once sleep starts, the [ordinary wake rules](sleep.md) apply.
  Both views animate a sleeping rider relative to the carrier, including during jumps. As consciousness
  returns, the game checks whether the rider can stand (`Body.cs:1818-1855`). It restores mass and
  collision together when eligible. A recovered rider steps down onto a clear floor within reach.
  With no such floor, normal falling applies. Injury can still prevent recovery after release.
- **The rider sits at the same height on every screen.** An earlier asymmetry put the rider above the carrier on one side and below on the other: "when the host rides on a guest's back, the host's own view shows the host body higher than the guest, while …".
- **The rider's position follows smoothly.** A rider that teleports to the carrier's position is the defect the smoothing
  family fixed: the accepted reading for the third-party view leaves a remainder of "≤1 px interpolation".
- The relation is one carrier and one carried body at a time, and the menu's carry action is only offered where the
  relation can exist.
- **A carrier's slowness is the game's own product, not a CUO penalty.** `Body.cs:78-90` multiplies the leg-strength average,
  `0.7f` when the chest is dislocated or the head broken, the stamina curve, `1f - temporarySlowdown`, the weight and
  temperature multipliers and the food curve, then scales by `(1f - overEncumberance²)`, by `0.9f` above `125f` thirst and by
  the stimulant term — so a carried body's extra load slows the carrier for a reason the game already had, and a CUO rule that
  adds its own carry penalty would double it.

## Refusals

| Condition | The player reads |
|---|---|
| the target is already carried, or the carrier is already carrying | the action is not offered |
| the carrier cannot carry (dead, downed, left the world) | the carry ends; nothing is left attached |

## Who judges

Each client presents the relation from the body state it holds: the rider's own client suppresses the sit presentation, and
the carrier's clone replays the ride rather than the native sit clips. Whether the relation holds is the host's body-state
fact.

## What travels

The carry relation as body state: who carries whom, and the pose the carried body is in. No presentation travels.

## What the player sees and hears

A teammate on the carrier's back, in the ride pose, moving with the carrier — and put down cleanly when the carry ends.

## Records

[Rider sleep](../../backlog/done/sleep-while-riding.md) covers nap eligibility, recovery and dismount.

Decision 155 ("Carry relations require a live carrier; kernel invariant"). Accepted:
`../../backlog/done/carried-player-idle-sit-suppression.md` — its accepted cycle introduced "a single pure carried-ride pose
rule (`CarriedBodyPose`)" applied across the presentation family.

## Gaps

- Whether a carried player can act (use an item, be treated) while carried is not recorded here yet.
- The item-transfer path between a carrier and a carried body is not recorded here yet.
