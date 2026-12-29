# Player versus player combat

- Status: Done
- Reopened and completed: 2026-12-29
- Priority: Low
- Category: Combat and host rules

## Expected outcome

Players can fight each other with the same actions they use against enemies. A swing
has a visible follow-through and takes time to recover from, even on a miss. A player
who has moved clear on the attacker's screen before an instant strike should escape
injury. A player dodging a flying arrow can move clear on their own screen. On a hit, both players should
see a consistent outcome that reflects the weapon, the body part struck and its armour.
Cover the base game and CasualtiesCraft. The base game must work without the add-on.

## Design

The [combat](../../design/game/combat.md) and [firearm](../../design/items/firearm.md)
pages describe the attacks. Apply the [authority model](../../design/model/authority-and-judgement.md)
to shared outcomes.
The earlier [PvP switch](../done/hide-inactive-rules.md) had no gameplay effect.
[Arrow contact](../done/casualtiescraft-integration.md#player-contact-under-latency)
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
- Distinguish immediate actions from attacks with travel time. Preserve the
  opportunity to dodge a flying arrow. A late arrival in an empty arc must
  not turn a miss into a hit.
- Preserve the distinct rhythms of hits and misses. A slow connection must
  never allow a second swing during hit recovery. Keep movement and aiming
  responsive.

### Reopened decision

The original design used the body seen by the attacker for extra recovery and
the target's later position for injury. An ordinary movement between these two
moments could leave the attacker paying for a hit that caused no injury.
Waiting for confirmation at the shorter miss duration would allow early
repeats. Shortening a longer recovery on receipt would also make the next
swing depend on the network. Both approaches are rejected.

At the instant of a melee swing, powered tool pulse or hitscan shot, use
the attacker's rendered target and cover. Set hit or miss, feedback, cost
and recovery in that action. Do not wait for a response, shorten recovery
on rejection or start it again on delivery. Movement after contact cannot
change that choice. The host routes valid hits and the body owner applies
injury to the original limb. A replacement body never inherits an injury.

A defender can receive an instant wound after moving clear locally. This
trade-off keeps the same visible swing and recovery for either attacking
role. A physical arrow still gives the defender its whole flight to dodge.
Check ordinary gunfire against enemies and buildings with PvP off too.
Those contacts must reach the shared world just as tool hits do.

## Run sheet

- [x] Settle the contact rule for swings, tool pulses and instant shots.
  Check reach, cover, overlapping players and stale or replaced bodies.
- [x] Keep recovery and wear consistent with contact. Preserve native costs
  and fatigue. Test another input between the miss and hit deadlines under
  delay, duplication and loss.
- [x] Verify with delayed peers and native actions. Keep airborne arrows dodgeable.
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

### Focused acceptance plan

Use one isolated direct IP session. Machine checks compare native health,
condition, battery, stamina and recovery on both sides. Press the machete
again between the two recovery deadlines with delivery delayed past that
point. A hit must block the repeat and a miss must allow it. Move away
between contact and delivery. Check narrow pulses, pellets, the powered
blade, cover and ordinary gunfire on shared targets with PvP off. Review
the recorded meter samples for a second start. Preserve prior arrow
flight evidence unless that path changes.

## Verification after reopening on 2026-12-29

The original design separated a swing's recovery from the victim's later
contact check. A delayed hit test failed with that implementation. The replacement tests
move a body into and out of range between attack and delivery, then compare both
the wound and the attacker's immediate result. They also check recovery when a
packet is lost, duplicate delivery, three players, cover, distinct lives and
returning members. See [PlayerCombatTests](../../../tests/CasualtiesUnknownOnline.Tests/Session/PlayerCombatTests.cs).

The Debug and Release solution builds had no warnings or errors. All 8,763
functional tests passed. Format verification reported zero changes. The first
repository checks caught stale source quotes, an overlong coverage row and
outdated file counts. All 951 repository checks passed after those corrections.

### Two-client results

Steam build 27388784, direct IP, isolated saves, desktop host and sandboxed guest.
Both clients loaded the Release Acceptance build with all optional mods, version
`0.1.0+9563a5f3534f47bfa365151f1ec272dbee6720db-dirty`. All 65 files matched and
each adapter verified 378 patch targets. The SHA-256 digests were

| File | SHA-256 |
| --- | --- |
| GameAdapter | `B43314B1AED03C1332485697AAC5AB7C3FF2EFF93A0AD30F5916A4A1EE8AF6EB` |
| Runtime | `1F141CD712ECDC9168F3CD82B4D52B8662E0D886992B89F3CF8F85966BAABA3B` |
| Protocol | `9C347A9E60D0FC8B264D5B36213128C43EAE8CF43A976469597B8EF1848E4BDA` |
| CasualtiesCraft | `ACBA954D7AE43DFC5F20A6AB7241F8F135F6481A70FA86BE1877335DFA886FD1` |

Run `host-rule-toggles` in a fresh world. It passed in 16.1 s. Use a flat wooden
lane, heal between trials and aim at the other player's torso. Use
[player-combat](../../../tools/acceptance/recipes/player-combat.cs) to equip the
weapon and read the attacker's resources and the target's wounds. For the timing
pair use [net-conditions](../../../tools/acceptance/recipes/net-conditions.cs)
on the guest with 2,500 ms outbound delay, no jitter and no loss. Use `gap`,
then `frames` to read the next attempt. Clear the delay after delivery.

| Action | Observation |
| --- | --- |
| Guest machete at three units with PvP off | Recovery 0.35 s, full condition, no host wound. |
| Same swing with PvP on and delay | Recovery 0.8085 s, stamina 100 to 99.25, condition 1 to 0.9973684. At 0.400 s the repeat left recovery, stamina and wear unchanged. The meter drained once. The host moved from x=18.5 to 34.5 before delivery, had no wound there initially, then one wound with skin 67.21 and bleeding 11.53. |
| Guest swung into empty space with delay | The first miss took 0.35 s. The initial recorder filled up while waiting for the retry. After suppressing repeated empty meter samples, a second trial took 0.363 s. The next input at 0.717 s started another swing, spent 0.75 stamina and left condition unchanged. No host wound. |
| Guest unarmed with an immediate hand switch | One wound on the host, 0.70 s recovery, one stamina spent. |
| Host powered electric machete with an immediate hand switch | One guest wound, skin 37.60. Recovery 0.4928 s and battery 100 to 99. |
| Host heavy drill at three units | One guest wound. The supplied battery started full. One pulse took charge from 300 to 299.7619 and set 0.16 s recovery. |
| Host pistol with a wall, then a clear line | No guest wound behind wood, one fragment after removal. Each discharge used 0.002 condition. |
| Host shotgun at six units | Eight pellets produced eight fragments split five and three across two guest limbs. |

### Cooperative gunfire

The original shared shot hook reported entity health loss only during a host
ceiling turret shot. A guest firing a handheld gun could damage an animal locally
and then lose that damage to the host's state stream. Melee already reported the
loss. A player shot now uses the same reporting path regardless of the PvP rule.

With PvP off, use `/spawn` for a spike trap over wood and a shadecrawler in the
same lane. Compare `targets` on each side before and after `fire`. Keep the
barrel clear of terrain. An early shot started in the floor and missed. A high
firing platform cleared the muzzle. The short-range shotgun trial also missed.

- A guest pistol hit reduced the trap from 800 to 715.3407 on both clients.
  A later host pistol hit left 615.5677 on both. Neither player was wounded.
- Use `hold` on the host to pin the summoned animal at (30, 485). The guest
  pistol dealt 77.35085. Both sides retained 22.64915 health across later updates.
  Add the same delay, fire again and move the target to (33, 487) on the host.
  It still had 22.64915 there before delivery. The host received 94.41006 damage
  once and both sides removed the animal. The trap kept its own health.
- Both clients logged two sample-content warnings during setup. The offline guest
  logged one Steam warning and two Steam errors. Two guest item ownership warnings,
  on entry and during delayed death drops, each returned to zero mismatches at
  the next sample. Both clients exited and their configuration backups were restored.

### Scope after reopening

Instant attacks use the attacker's view for both contact and recovery. The
receiver still owns armour and injury on the struck body. The host verifies
the sender and the reported path without reconstructing another client's view.
The weapon checks used native actions in process. The delayed trials measure
controlled delivery. Internet performance remains unmeasured. The two cooperative targets
exercise both shared health paths. Individual prefabs and independent attacks
by guards, gun mines and other turrets were not tested here. The unchanged
arrow flight and dodge checks below still apply.

## Original verification on 2026-12-29 before reopening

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
