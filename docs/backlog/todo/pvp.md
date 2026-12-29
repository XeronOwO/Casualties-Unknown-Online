# Player versus player combat

- Status: Todo
- Priority: Low
- Category: Combat and host rules

## Expected outcome

Players can fight each other with the same actions they use against enemies. A swing
has a visible follow-through and takes time to recover from, even on a miss. A player
who moves clear before contact should escape injury. On a hit, both players should
see a consistent outcome that reflects the weapon, the body part struck and its armour.
Cover the base game and CasualtiesCraft. The base game must work without the add-on.

## Design

The [combat](../../design/game/combat.md) and [firearm](../../design/items/firearm.md)
pages describe the attacks. Apply the [authority model](../../design/model/authority-and-judgement.md)
from `docs/design/model/authority-and-judgement.md` to shared outcomes.
The earlier [PvP switch](../done/hide-inactive-rules.md) had no gameplay effect.
[Arrow contact](../done/casualtiescraft-integration.md#player-contact-under-latency)
already works for CasualtiesCraft and has its own rules for other players and self-hits.

### Reference findings

- On [Steam build 27388784](../../development/release-baseline-audit.md#baseline),
  `Body.Attack` starts recovery before checking for contact. It adjusts recovery on
  animal hits but has no equivalent melee path for a second player's limbs.
  A native machete has a base recovery of 0.35 seconds and a sledgehammer 0.66.
  CUO's [fatigue modifier](../../../src/CasualtiesUnknownOnline.Runtime/GameAdapter/MeleeRecovery.cs)
  already slows strenuous swings at low stamina.
- Ordinary `GunScript.Fire` shots skip bodies. `TurretScript.Shoot` demonstrates
  how gunshot wounds affect armour, tissue, bleeding, bones and vital organs.
- Together 5.5.8 distinguishes blunt trauma, cuts and gunshot wounds. Use it as a
  reference for injury types. Derive CUO's balance and timing independently.
  For example, the CasualtiesCraft electric machete has
  [300 attack damage when powered](../../../src/CasualtiesCraft/ToolActions.cs)
  and [800 cutting quality](../../../src/CasualtiesCraft/Data/items.json).
  The native machete has 50 and 200 respectively. Multiplying these values
  would make the extra cutting damage 24 times as high under equal conditions.
  This comparison concerns one part of a hypothetical hit.

### Proposed behaviour

- Start with PvP off for cooperative sessions. Give the host one clear rule for
  attacks on other players, including arrows. Keep self-injury separate. Resolve
  the existing arrow-only option without requiring two switches to allow one hit.
  Decide how to preserve selective arrow play and handle rule changes mid-attack.
- Use the actual attack's reach, strength, timing and cost. Distinguish blunt
  impact and fractures from cuts and bleeding, and account for protection at
  the struck limb. Tune wound severity against representative weapons and armour.
  Keep the arrow's relative speed and condition relevant. Check both power states
  of the electric machete. Its medical action remains a separate interaction.
- Start recovery with the attack. The animation and earliest possible next attack
  should agree. A heavy hammer should take longer to recover than a machete.
  Switching hands, weapons or targets must not cancel recovery.
  Apply contact and fatigue modifiers once. A late reply must not restart recovery
  or cause another swing. Preserve sustained tools, gun cycling and bow draw timing.
- Use the target's view for contact and the host for shared rules, obstruction
  and conflicting claims. Reuse one shot or swing across peers. Confirm injury
  feedback only for a resolved hit. Keep ordinary movement and aiming responsive.

## Run sheet

- [ ] Inventory native and mod attacks, including unarmed strikes, melee weapons,
  sustained tools, firearms, projectiles, thrown items and player-triggered blasts.
  Record which effects count as attacks, which remain world hazards, and why.
- [ ] Map each attack to injuries, protection, recovery and resource costs. Charge
  stamina, ammo, battery use and wear once at their respective triggers. Compare
  light and heavy weapons, hits and misses, and fresh and exhausted attackers.
- [ ] Connect host rules, templates, commands, late joins and saved sessions to
  the same effective policy. Check both languages with and without CasualtiesCraft.
- [ ] Test both attacking roles and guest against guest. Cover dodging, walls,
  overlapping targets, simultaneous attacks, repeated inputs, weapon swaps,
  interrupted attacks, delayed or duplicate reports, disconnect and respawn.
- [ ] Verify visible recovery and damage in live play. Check that each legitimate
  impact applies once, including distinct pellets and sustained tool strikes.
  Confirm unchanged PvE, medical care, environmental hazards and shared progression.
