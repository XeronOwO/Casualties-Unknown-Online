# Enemies: spawning, hitting and who judges

The world's enemies in co-op — how they come to exist for the party and who decides whether one hits a player.

## What the player does

Meets an enemy in the world, fights it, and is hit or avoids the hit. The player expects an enemy they can see to be the
same enemy the others see, a hit they see land to be the hit that lands, and damage to follow the picture on their own
screen.

## What the game itself does

The world generates its enemies and its own combat resolves a hit against a body. In co-op the world and its enemies are
the host's, and every other client holds them as projections.

## Rules and states

- A melee confirmation belongs to the attacker. Nearby listeners hear the
  swing at the attacker and the impact at its target. Keep the native
  spatial mix through 32 units and fade the remaining sound to zero at 64.
  A distant hit still updates health, animation and drops.
- An enemy's target does not choose the party's music. Each crystal inside
  64 units refreshes the listener's own two-second threat cue. Remote copies
  do this without running AI. The elder switches stages everywhere but only
  changes tracks inside the native 45-unit field. A listener leaving a fight
  keeps the game's own fade and any competing local threat.
- The laboratory starts its two escape layers on the accepted scientist hit.
  Guard and turret threats change their balance. Reaching the ventilation
  route starts the next sequence. Give native music sources priority over
  ambient voices when the mixer fills. Keep volume settings and silence
  during cutscenes or unconsciousness under native control.

- Each damaged turret owns its spatial countdown sound. The sound ends with that turret
  on every client, including after a remote hit or a layer change. Other turrets, shots,
  target acquisition sounds and actual detonations keep their normal playback.

- **Targeting and contact are separate.** In build `27388784`, `SpiderHandler.cs:65-104` subtracts
  `Time.deltaTime` before `if (this.moveTime <= 0f)` and uses one overlap for both chase and retreat.
  The [host decision](../../backlog/done/enemy-combat-order-policy-kernel.md) keeps "the native local result
  winning ties". A nearer member can supply the point without adding a physical collider to the remote body.

- **Spawn classification.** An enemy the world generates is classified by the host as a runtime spawn, so the party
  materialises the same enemy instead of a contained failure: the accepted record was found when "both sandboxed clients
  logged 176 contained materialization failures at world entry while the host logged none".
- **The victim's own screen decides.** A hit is judged on the screen of the player it lands on: "a victim that sees no
  contact takes no damage, the victim's own screen decides". The host's own body stays on the game's native path.
- **A notification applies at most once.** The broadcast carries a per-enemy sequence, so "a repeated or reordered
  notification applies at most once (the ledger's per-enemy sequence)"; every in-world guest receives it with the same
  sequence, and a guest out of world receives nothing.
- **A guest never decides the hit for another player**: the ensemble is the victim's screen plus the host's arbitration,
  never a third player's view. The code names the same split: `src/CasualtiesUnknownOnline.GameAdapter/Character/EnemyCombatReplay.cs`
  "JUDGES an announced enemy attack against this client's own view — the frozen enemy copy it renders and its own" state,
  so the replay is the victim's judgement and never a re-simulation of the attacker's.
- **A crystal's threat is a function of its health, and a boss changes behaviour at two exact health lines.**
  `CrystalEnemy.cs:55` scales its presence with `1f - build.health / 450f` (its windup sound pitches and swells with speed and
  proximity), and it plays `crystalenemywindup` before the attack raycast. `ElderThornbackBehaviour.cs:81-99` switches stage at
  `build.health < 3750f` (leg speed +1, move force ×1.35, move wait ×0.6, new drone) and again at `< 2500f` (leg speed +1, move
  force ×1.25, wait ×0.5, retreat health cleared, look force ×1.8), with its shader progress `(6000f - health) / 6000f * 8f`.
  A remote player's fight therefore has the same two audible/visible stages, because the health that drives them is the host's.
- **A crystal's own effect decides its polarity and radius, so it must be TOLD, not derived.**
  `CrystalGravity.Start` (`CrystalGravity.cs:8-14`) picks `forceMult = Random.value > 0.5f ? 1f : -1f` at creation and each frame
  pulls every non-kinematic body within `16f * crystalSize` toward or away from it, with `crystalgravityloop` at
  `17f * crystalSize`. A client that computed the polarity itself would eventually disagree with the host's crystal, which is
  why the crystal's state travels (see the enemy state row in `../audit/code.md`).
- **Every crystal VARIANT rolls its own parameters, so the modifier is state rather than a kind.** `CrystalTemperature.cs:16-18`
  sets `heater.desiredTemp = Random.Range(20f, 50f)` and `tempLerpStrength = Random.Range(0.025f, 0.06f)`; `CrystalDripping.cs:12`
  picks its liquid at `Random.Range(1, 3)`; `CrystalMimic.cs:10` spawns `Random.Range(1, 3)` enemies; `CrystalMetamorphic.cs:27`
  picks `Random.Range(1, 5)`; and `CrystalUnstable.cs:55-58` blasts with `structuralDamage = 1000f * crystalSize` and
  `muscleDamage` up to `30f * crystalSize`. A client that renders a crystal modifier must be told those numbers — deriving them
  from the crystal's name would show a different hazard than the host's.
- **A trap's damage is randomised per hit and cut by the victim's armour.**
  `BearTrap.cs:31-43`: a trap that rolls "`Random.Range(0f, 1f) < 0.5f`" bites the limb for
  `skinHealth -= Random.Range(70f, 100f) / GetArmorReduction()`, `muscleHealth -= Random.Range(50f, 100f) / …`,
  `bleedAmount += Random.Range(14f, 18f) / …`, `DamageWearables(0.9f)` and `brainHealth -= Random.Range(0f, 40f)`.
  `BarbedFence.cs:29-32` is the lighter family: `skinHealth -= Random.Range(10f, 25f) / …`, `bleedAmount += Random.Range(1f, 3f)
  / …`, `pain += Random.Range(20f, 60f) / …`, `DamageWearables(0.2f)`. A blast mine arms on pressure and detonates after
  `0.8f` s (`MineScript.cs:31-40`), or on destruction below `0.5f` health.
  `src/CasualtiesUnknownOnline.GameState/Domains/Entities/EnemyState.cs` holds `EntityId`, `PrefabId`, `Health`,
  `RuntimeSpawned` and `Stunned`, with "high-frequency position/velocity remains a stream" — so an enemy's position is a
  stream fact and its identity, health and spawn kind are decisions. `EnemyCombatEffectKind.cs` names the proximity effect
  families a result can carry: `ElderHorrorTick`, `ElderHorrorDefeat`, `XalorisSepticTick` and `GrabberGrabbed`.

## Refusals

A guest reserves the sequence on arrival. A bound attacker acts immediately.
A chase, bite or crystal lunge can arrive before the corresponding animal.
On the first announcement the host brings the next delta forward for
each member whose stream has yet to include that enemy. The guest
allows up to 250 ms for the matching copy, identity and first pose. Check local sight or contact only after binding and applying
the pose. Unrelated animals can act while one is waiting.

The queue holds 128 notices. The oldest expires on overflow. Repeats cannot
renew the deadline. A removal cancels pending actions even if no state ever
arrived. Generation, roster and session resets clear waiting actions. The
host never resends an attack or decides that a delayed hit landed.

## Who judges

The VICTIM judges whether the hit landed, on its own picture and its own timeline; the host arbitrates the resulting
damage and broadcasts it with a per-enemy sequence. This is the general rule of decision 184 applied to combat: the
affected side decides, the host orders.

## What travels

The enemy's existence and state from the host; a hit's notification with its per-enemy sequence; the resulting body state.

For a player or environmental hit on an enemy, the [retail audit](../../backlog/done/retail-multiplayer-audit.md#repeated-entity-snapshots)
requires that “Moving targets use their host roster ID.” The host resolves the exact binding in
the current layer before relaying the hit. Observers play the effects once and read surviving
health from the state stream. A lethal event can remove the copy before the roster removal arrives.
The animal's position never becomes a building health record.

A present enemy row can have zero health. Native overkill maps to zero if
finite. A second damage sample at zero leaves the row and its placement
intact. A snapshot or a Continue writes that health directly on the bound
body. Calling the native damage setter here would destroy an ordinary
guest copy below 0.5 and could replay the death routine. Actual hit
processing is separate. Only a confirmed removal takes the identity
out of the roster and records its tombstone.

## What the player sees and hears

The attacker immediately sees the local health drop. The guest tracks it from the last known
host health before the first hit. A drop in the next update can already include that hit, even
when no older update arrived in between. Only the outstanding damage stays on the display.

## Records

Decision 184 (the affected side judges). Accepted: `../../backlog/done/enemy-hit-determination-local.md` (31 tests green, the
matrix quoted above), `done/enemy-runtime-spawn-classification.md` (all five rows, the contained-failure finding),
`done/enemy-generation-pairing-late-join.md`, `done/enemy-snapshot-binding-recovery.md`.

## Gaps

- The enemy roster's own kinds and their attacks are the game's data and are not tabulated here yet.
- How a late joiner receives enemies already in flight is recorded in the pairing ticket rather than stated here.
