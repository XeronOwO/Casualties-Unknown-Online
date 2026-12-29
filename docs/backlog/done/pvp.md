# Player versus player combat

- Status: Done
- Completed: 2026-12-29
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
to shared outcomes.
The earlier [PvP switch](hide-inactive-rules.md) had no gameplay effect.
[Arrow contact](casualtiescraft-integration.md#player-contact-under-latency)
originally had two switches in CasualtiesCraft. The shared host rule now governs other
players. The arrow self-injury switch remains independent.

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

### Interaction and rules

- Start with PvP off. One host rule covers attacks on other players, including
  arrows. Keep arrow self-injury independent. A shot released while disabled
  cannot become harmful in flight. Turning the rule off cancels unresolved hits.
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

- [x] Inventory native and mod attacks, including unarmed strikes, melee weapons,
  sustained tools, firearms, projectiles, thrown items and player-triggered blasts.
  Record which effects count as attacks, which remain world hazards, and why.
- [x] Map each attack to injuries, protection, recovery and resource costs. Charge
  stamina, ammo, battery use and wear once at their respective triggers. Compare
  light and heavy weapons, hits and misses, and fresh and exhausted attackers.
- [x] Connect host rules, templates, commands, late joins and saved sessions to
  the same effective policy. Check both languages with and without CasualtiesCraft.
- [x] Test both attacking roles and guest against guest. Cover dodging, walls,
  overlapping targets, simultaneous attacks, repeated inputs, weapon swaps,
  interrupted attacks, delayed or duplicate reports, disconnect and respawn.
- [x] Verify visible recovery and damage in live play. Check that each legitimate
  impact applies once, including distinct pellets and sustained tool strikes.
  Confirm unchanged PvE, medical care, environmental hazards and shared progression.

## Verification on 2026-12-29

**Passed.** Debug and Release builds completed without errors or warnings. The
solution passed 8,755 functional tests and 951 repository checks. Format verification
reported no changes. To repeat, build the solution, run its tests and check formatting
with the [repository commands](../../../AGENTS.md#workflow).

The two-client checks used Release Acceptance builds of `0.1.0+f7c116990e573efba75d2ec788a3589877416ed5-dirty`
on Steam build 27388784, a desktop host and a sandboxed guest over direct IP.
Both clients reported 378 verified patch targets. Use isolated saves. Make a flat
wooden floor with clear air above, heal both players between trials and aim at the
other body. Use [player-combat](../../../tools/acceptance/recipes/player-combat.cs)
to equip a supplied item, swing, try an immediate second attack with the other hand,
fire, or draw a bow. Read the victim's limbs and the attacker's resources after the
exchange. The recipe invokes native actions and samples the recovery meter.

### All optional mods installed

The first live switch test failed. The editor had bound two boolean options in the
wrong order. Named bindings fixed that mistake. The corrected build matched 65
installed files. Both adapters had SHA-256 `F216AEF0A5EFD4CB769BBD9C3F722B5379493C6AD0EDC2D574A6B29725300F18`.
The runtime was `3BD82EB779E810D0A8B2095E785718D71117D091D339502B221B8E84317BF5C4`
and the add-on was `E933193DB1D617E9EB683C2046459A6A5C7157FE76FD12A6F9BF6C946D2358B5`.
The crafting case passed. Changing shared blueprints left PvP enabled on the guest.

| Action | Attacker | Target |
| --- | --- | --- |
| Host machete, four units, rule off | 0.35 s recovery, stamina 100 to 99.25 | Guest unharmed |
| Host machete, same distance, rule on, immediate repeat | 0.8085 s, stamina 100 to 99.25, condition 1 to 0.9973684 | One guest wound, skin 67.18, bleeding 11.58 |
| Guest sledgehammer with immediate repeat | 1.6632 s, stamina 100 to 97, condition 1 to 0.99875. Visible meter fell from 80% through 49% and 4% to zero | Host suffered a fracture |
| Host electric machete, same guest limb in separate trials | Powered recovery 0.4928 s, charge 100 to 99 | Unpowered skin 57.77 and bleeding 14.91, powered skin 37.62 and bleeding 22.03 |
| Host heavy drill at four then three units | Out of reach no charge spent. Two close pulses at 0.16 s each took charge from 300 to 299.7619 to 299.5238 | No distant wound, two close wounds |
| Host pistol with a wooden wall, then without it | 0.002 condition per discharge | No injury behind cover, one fragment after clearing the wall |
| Host shotgun | One discharge, eight rolled pellets | Seven fragments across four limbs, counts 1, 1, 3 and 2 |

With 65 ms of simulated delay in each direction, place the archer at x=18 and the
guest at x=36. Use a metal bow, plastic arrow and the arrow-crossing recorder.
A full draw at speed 146 produced one fragment in the stationary guest and consumed
the arrow. Moving the guest up 4.5 units on first sight avoided injury. A stationary
guest was also unharmed with PvP off. A weak release below the speed threshold
and an earlier crossing with a 325.6 ms guest frame gap were inconclusive. Sampling
on the archer while the recorder ran independently on the target avoided polling
the guest during the crossing. The trials do not establish an Internet hit rate.

The attack checks emitted no warnings or errors. Setup included sample-content
warnings, guest offline Steam diagnostics and a transient item custody warning.
The subsequent fix for non-player arrow feedback and the reconnect change are
covered separately below.

### Standard installation

The first Standard attempt exposed seven stale add-on files in the guest sandbox. Admission
correctly refused the mismatch. After removing the verified test copies, all 58 files
matched on both clients with neither optional add-on installed. The adapter SHA-256
was `90DCECF984B7C23F7203E3D8BA4D8464F736A1BE322C8FA810BB8076D840A72A`
and the runtime was `F2EE4CD463FE07B87F823122743720A2F9C8D369C363A9AB31EFD2B943973A05`.

- The `host-rule-toggles` case passed in 16.4 s. The guest saw the change to
  player damage, unchanged blueprint sharing, then the original rule. An unrelated
  assertion had expected a different spelling of the push rule despite the correct
  refusal. The repeat checked the local refusal event and reason key, the stationary
  target and the enabled carry action.
- The guest's unarmed repeat at three units took stamina from 100 to 99 and set
  0.70 s on both body and meter. The host had one wound on an armoured limb
  (protection 1.25, skin 85.40, bleeding 3.44). The meter visibly emptied.
  With the other player out of reach, `melee-fatigue` measured 0.20 s and
  0.345 s recovery at 100 and 10 stamina respectively.
- At fourteen units the host machete spent 0.75 stamina, kept full condition
  and recovered in 0.35 s. At three units the repeat spent the same stamina,
  took 0.8085 s and left condition 0.9973684. The guest went from no wounds
  to one, with skin 67.19 and bleeding 11.57.
- No warning or error during the checks. Both clients logged two sample warnings
  on startup. The guest also logged one offline Steam warning, two Steam errors
  and one transient item custody warning before the first case. Both clients
  exited and both configuration backups were restored.

### Regression boundaries

- `PlayerCombatTests` exercises the two directions of attack, a three-peer contest,
  equal-distance ties, distinct pellets and pulses, repeated delivery, late replies,
  a different body, leaving the scene, loss of a member and a rule change in flight.
  A new process rejoining with the same identity initially lost its first attack.
  Clearing old observations and sequence numbers on world entry and departure
  fixed both direct re-entry and a return through the menu.
- `ConfigurationProfileStoreTests` checks applying and rolling back a saved rule
  template. `HostRuleReplicationTests` checks announcements and late entry.
  The host setting is stored with the other BepInEx rules. Wounds use the existing
  body state. A pending attack is never saved as a future injury.
- `CasualtiesCraftArcheryTests` covers disabled and re-enabled player damage,
  arrow self-injury and the non-player impact path. The latter guard was corrected
  after the live bow trial so a hit on scenery or an animal keeps its feedback
  when PvP is off. The add-on's treatment action and area blasts retain their
  existing paths. The weapon checks exercised the native calls, without measuring
  physical input latency, human perception of sound or long-term PvP balance.

### Scope check

The normal actions now cover empty hands, the native contact tools, single shots,
pellets, CasualtiesCraft blades and moving arrows. The [weapon table](../../design/game/combat.md#player-combat)
distinguishes loose objects, healing and area hazards. The disabled rule leaves
cooperative play available. The shared cooldown belongs to the body, while hit costs
refer to the original tool. Switching hands mid-recovery did not produce a second hit.
Simultaneous attacks with duplicated traffic passed both immediately and at 65 ms each
way. English and Chinese labels, help and configuration guidance describe one host
rule in both installations. Multi-guest contention, reconnection, armour comparisons
and rule templates have automated coverage. The live trials used two clients.
