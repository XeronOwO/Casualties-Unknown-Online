# Combat

Cited from the 1.0 decompile (`reversing/release-1.0/Assembly-CSharp/`).

## Weapons are state machines

`GunScript` owns a weapon's live state: jam chance, racked round, safety, magazine, chamber
(`GunScript.cs:8`). The jam probability is a function of the item's condition — above half condition it ramps from 0
to 0.0025, below half from 0.0025 to 0.1 (`GunScript.cs:11-20`) — so a worn weapon misfires more, and the panel's
condition number is a combat stat. Loading goes through three paths: a magazine, a single round, or a direct-feed round,
each consuming the ammo item (`GunScript.cs:60-90`); `TryRack`, `ToggleSafety` and `UnloadMag` are the player's other
verbs (`:47`, `:53`, `:90`). Ammo items carry their own type, calibre and round count (`AmmoScript.cs`).

## Every attack is data

`AttackInfo` describes an attack: damage, knock-back, reach, structural damage, cooldown, stamina cost, a piercing flag,
the animation and the swing sounds (`AttackInfo.cs:8-32`). The same shape serves the player's melee and an animal's
bite, which is why a mod that mirrors an attack must read this object rather than hard-code numbers.

## What takes damage

- Bodies take limb damage through the body's own paths (see `medical.md`).
- Buildings and props implement `Damageable`, whose `Damage(float)` subtracts from the block's `health`
  (`Damageable.cs:15-19`); the block table and its sprite states are in `world-objects.md`/`traps-and-events.md`.
- `DamageNumberScript` is the floating number the game shows on a hit.

## Player combat

The [PvP ticket](../../backlog/done/pvp.md) covers the multiplayer additions on
Steam build 27388784. The host allows direct attacks in Rules under Player interactions.
The default is off. Self-injury, healing and hazards still have their own triggers.

| Action | Wound and cost |
| --- | --- |
| Empty hand | Natural claws cut according to their condition. A prosthetic strike bruises. A confirmed contact wears the claw or prosthesis. |
| Hand tools | Blunt tools bruise. A sledgehammer is more likely to fracture bone or cause internal injury. Blades and pointed forks open bleeding wounds. A plain miss spends stamina but no contact wear. |
| Drills and plasma cutter | Each native pulse has its own short reach, recovery and battery cost per hit. |
| Firearm | Each [pellet](../items/firearm.md) keeps its own rolled path. A hit may fracture bone, injures tissue and leaves shrapnel. The native discharge owns ammunition, condition and recoil. |
| CasualtiesCraft | The electric machete works without a battery and cuts deeper on power. A powered hit drains one unit of charge. Its limb action remains medical. Bow and thrown arrows use the flight and speed already observed by the archer and target. Arrow self-injury remains optional. |

Resolve an instant attack on the attacker's screen. Before native damage changes cover,
intersect the melee sweep or narrow ray with the disabled colliders on the visible limbs.
The nearest unobstructed limb wins, breaking ties between players by member ID. A drill
pulse and each pellet have their own path. No player can walk into an old miss or walk
out of an instant hit while its message travels. A defender may learn of a wound after
moving away on their own screen.

The host checks the sender, activation, world, participants, sequence and consistency of
the point with the reported strike. It cannot reconstruct that screen from newer positions.
Only the struck player's client applies the wound to the named limb of the same living
body. A changed rule, departed player or new body can invalidate delivery without
changing the attacker's recovery. No other player needs to answer. Arrows instead have
a physical flight and keep their own 350 ms contact window and defender-side dodge.

The [injury model](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/PlayerInjury.cs)
scales enemy damage with diminishing returns above 60 for melee. A gun has a separate scale.
The struck limb supplies armour. A head hit can impair consciousness and a vital hit can cause
internal bleeding. Quality values describe crafting, so a stronger cutting tool does not get a
second damage multiplier. A hit on an animal and a player in the same native swing pays wear once.

Body.Attack (Body.cs 2042–2269) commits the result before the item action returns.
A miss uses the native swing duration. On contact take the longer of native recovery
and the weapon's hit duration, then apply fatigue once. The body and meter keep the
same deadline when the player switches hands. No network message starts, extends or
shortens it. Native tools and mod actions consume the single return value for wear.
Sustained tools, gun cycling and bow draw use their own cadence.

Ordinary loose items have no direct attack on collision (Item.cs 240–249). Their physics remain
active. Blasts, including placed charges and ruptured bags in [CasualtiesCraft](../../../src/CasualtiesCraft/BlastSession.cs),
remain shared hazards. A detonation affects the area, including the person who triggered it.
Turning player combat off grants no immunity to explosives or trap damage.

## The named enemies

- The spider (`SpiderHandler.cs`): its aggression is rolled against its own health share — a hurt spider is more
  likely to chase (`:68-75`) — its attack emission rate grows as its health drops (`:111`), and its movement force
  scales with health too (`:128`). A low-health retreat threshold exists (`:75`).
- The elder (`ElderThornbackBehaviour.cs`): a 6000-health boss with staged behaviour — a new stage at 3750 and at 2500
  health (`:59`, `:82`, `:94`), its material's progress driven by health (`:110`), a 45-unit engagement distance
  (`:117`), and a stage that zeroes its retreat threshold (`:100`).
- `CrystalEnemy.cs`: a mobile crystal hazard (the crystal effects are in `traps-and-events.md`).

## Not covered here

- The ordinary animals' AI scripts are not among the 301 decompiled files — the release's animal behaviour may live in
  another assembly or be data-driven. Read the managed folder before relying on an animal's rule; this page names the
  gap rather than inventing the behaviour.
