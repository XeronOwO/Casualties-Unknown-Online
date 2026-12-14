# The game's medical system (1.0)

The body and treatment map uses the 1.0 decompile. The release update below names its own source revision.

## Body and limb state

`Body.limbs` holds the limbs; each `Limb` carries `skinHealth`, `muscleHealth`, `blood`, `bleedAmount`, `pain`,
`infectionAmount`, `dismembered`, `dislocation`, a `TourniquetScript`, a `SplintLimb` and `prostheticInfo`
(`Limb.cs:805` skin, `:809` muscle, `:825` infected, `:829` infection amount, `:833` pain, `:840` blood, `:948`
dismembered). The body above them carries blood volume/oxygen/pressure, brain health, consciousness, temperature,
hunger, thirst, sickness, radiation sickness, septic shock and trauma (`Body.cs:171-342`).

## Damage and its three states

- A limb's `skinHealth` and `muscleHealth` are the two HP bars the game shows; a prosthetic replaces the skin bar with
  muscle (`WoundView.cs:389`).
- Bleeding: every unblocked limb contributes `bleedAmount * bleedSpeedMult` to `totalBleedSpeed` (`Body.cs:3103`); a
  tourniquet sets `blockedBleeding`, which removes that limb's contribution.
- Pain: `averagePain` is the maximum over limbs of `pain - adrenaline * 0.5` (`Body.cs:3104`); adrenaline is a
  painkiller, not a heal.
- Infection: the per-limb `infectionAmount` sums into the body's septic shock, which rises by
  `sum * 0.00028 * infectionspeed` per second (`Body.cs:3130`); a limb's `disinfectionTime` is the disinfection window
  the wound window shows as a green ring (`WoundView.cs:468`, `:518`). A limb whose infection is present is marked in
  the health panel (`PlayerCamera.showInfection[limbIndex] = true`, `Item.cs:1761`).
- On retail 1.0.2 `Item.DoAmputate` only accepts a limb whose index is above 2 (head, chest and abdomen are protected).
  It has no infection or existing-wound condition. An attached organic limb opens the saw minigame; a fitted part is
  removed immediately (`Item.cs:7954–7969`). `Limb.Dismember` also removes the segments farther from the heart
  (`Limb.cs:127–176`; `TourniquetScript.cs:74–91`).

## Consciousness, dying and death

- `alive` is `brainHealth > 0` (`Body.cs:211`); `conscious` is `alive && consciousness > 30` (`Body.cs:221`).
- "Dying" (the game's own flag) is true for heavy bleeding, low blood, not breathing, hunger/thirst below 10, a septic
  shock above 75, out-of-range temperature, heavy radiation, fibrillation, out-of-range pressure/oxygen, an embolism or
  a stroke (`Body.cs:332`).
- Death is the harsher set: bleeding with blood under 30, oxygen under 50, starvation with muscle under 25, septic
  shock above 82.5, temperature under 27 or above 41.5, fibrillation above 60, cardiac arrest, pressure under 70
  (`Body.cs:342`).
- Brain damage accrues from low oxygen (`Body.cs:933`) and at 1.5 per second while the body is in the dying band
  (`:937`); the brain starts at 75-90 (`:1012`). Revival through the game's own path restores blood to at least 50
  (`:1017`).

## Treatments the player performs

- Bandages stop bleeding; splints fix dislocation; tourniquets block a limb's bleeding; disinfectants start a limb's
  disinfection window (`Item.cs:504`, `:575` set `disinfectionTime`); painkillers raise the pain ceiling, not the health.
- Amputation runs the saw minigame (`AmputationMinigame.cs`): the cut window moves from +120 to -380 as the cut
  progresses (`:40`), the progress grows with the hand's horizontal speed (`:110`), and a completed cut sets the limb's
  infection to zero (`:81`).
- Prosthetics: a limb with `prostheticInfo.hasProsthetic` is repaired through `TryProsthesisRepair` and its own
  minigame (`Item.cs:7967`, `ProsthesisRepairMinigame.cs`); a prosthetic limb is amputated instantly instead of cut
  (`Item.cs:7958-7961`).
- Defibrillation: `AEDMinigame` and `ManualDefibMinigame` own the shock rhythm; the manual path is a two-operator
  operation in the release.
- The wound window is the game's own surface for all of this: hovering a limb, the treatment buttons, the nap button
  (`WoundView.cs:178`), the "remove tourniquet/splint" special button (`:542-560`).

## What the mod must respect (not the mod's design)

- Injury is judged by the client that experiences it; the host keeps the world state and the arbitration between
  conflicts (decision 184). A wound action's native call happens on the patient's own client; the host records it.
- A limb's state crosses the wire as the limb's own fields; a report that the game's own rates cannot produce in one
  event is refused by the host (the limb plausibility bound, 2026-11-08).
- For teammate amputation the operator runs the native saw without acting on the displayed body. The patient checks the
  attached target locally, applies the measured saw exposure, and owns the native dismemberment and resulting drops.
  Closing the saw does not remove a limb. The host waits for the checked patient's result before settling completion.
  A fitted part uses the immediate procedure instead. The patient fits a stock replacement through their own native wound chart.
  For a member's self-fit, the host records the restored branch and consumes the exact carried device together; an ordinary
  limb report is not a fitting receipt. See the [retail controls and parity ticket](../../backlog/done/1.0-remote-organic-amputation-native-parity.md).

- The stock flesh rebuilder targets the patient's live head. Retail `Item.cs:1523–1571` requires at least three loaded
  pieces, spends all immediate pieces and retains the tool. Its branch order is first eye, face, second eye, then head
  tissue; the tissue branch sets skin and muscle to 100 and infection to 50. For a teammate, the patient checks the
  live head before payment and applies only the committed branch on that body. The host commits the exact stock load
  and treatment together. Journal or checkpoint recovery does not run the native payment again. See the
  [rebuilder ticket](../../backlog/done/1.0-remote-loaded-flesh-rebuilder.md) for the verified scope.

## 1.0.2 radwater injection

In 1.0.2, `Liquids.cs:931-956` makes `radwater` injectable. The native health delegate starts a timed
effect on the limb's body for 0.65 s per millilitre. The patient's client uses that delegate with the
host's drained liquid stacks.

On Debug `9054d9f8a` and game build `26666273`, two boxed IP clients passed the registered
`medical-injection` case and a radwater probe in 51.6 s through cleanup. The fixture filled a native syringe,
released it on the guest's wound view through the game's release path, and supplied two 10 ml increments
after the remote minigame opened. The host committed both increments on operation 2. The native and
authoritative readings for syringe `1675037245441` went from 20 to 0 ml.

Both radiation readings started at zero. The patient first showed 0.350 with 13.0 s on the native effect,
then 1.287 with 10.0 s left. The operator stayed at zero radiation with no timer.

On Steam build `27388784`, CUO `0.1.0+7c2d1617d172f75e00a1d3bbfbed8a7cd06d7d92`, the two boxed IP
clients repeated both injections in `coop-parity-20261215-al`. The guest's opiate reading rose from
0 to 83.884. The host then used radwater syringe `13460427505665`. Its native and authoritative
volumes both went from 20 to 0 ml. The guest reached 1.294 radiation with 10.0 s left while the host
stayed at zero radiation and zero time. The case stages the dose increments after the chart drop.

## Teammate blood draw in 1.0.2

The native inventory use for `bloodbag` and `bloodbaghuman` calls `Item.DrawBlood`
(`Item.cs:2086-2089`, `:2262-2265`, `:7935-7951`). It fills the bag's free space
from the selected body; the wound-view action instead calls `Inject(limb, 375f)`
(`Item.cs:2076-2085`). One is not a substitute for the other.

Drag your own blood bag onto the centre of a living teammate's displayed backpack.
The [host](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/PlayerItemUseExecution.cs)
checks the room's existing access rule, sight, the operator's ability to use the
bag, and its authoritative owner and revision. The donor can be unconscious if
alive. The host adds blood to the existing bag and subtracts its free volume
in ml divided by 25 from the donor in one result; it does not run the bag's
native draw on a display clone. A full bag does not draw. The donor's client
applies the blood volume and native puncture and sound; the bag stays with its
operator unless the original container's weight rule ejects it. Wound-view
injection remains separate. There is no player confirmation prompt; see the
[deferred consent design](../../backlog/future/1.0-cross-player-item-use-has-no-consent.md).

### Before support

On game build `26666273` and Debug `0.1.0+daf3ef56b282a198dc0e476292b6b402a68578d9`,
`blood-03` used one boxed IP pair. Each operator opened the teammate's backpack
via the Players tab. The fixture set a native 750 ml bag to 250 ml of blood
before pickup, staged the held drag, moved the acceptance pointer onto the
actual centre, and called the game's release with its EventSystem raycast.
It did not perform the initial pointer pickup or press the release key.

| Reading | Host operating on member | Member operating on host |
| --- | --- | --- |
| Actual release | `RadialCenter`, inside centre, drag cleared | `RadialCenter`, inside centre, drag cleared |
| Bag, native and host record | `1103806595073`, 250 → 250 ml, still carried by operator | `9801735935`, 250 → 250 ml, still carried by operator |
| Native blood volume | Operator and patient 100.000 → 100.000 | Operator and patient 100.000 → 100.000 |
| Patient projection | 100.000 → 100.000 | 100.000 → 100.000 |
| Operator's status line | “An injectable medicine goes through the medical view.” | Same message after the host returned the refusal key |

The two release windows counted host/member warnings of 1/0 and 1/1, all
expected refusal lines, and zero errors. The run took 85.5 s through cleanup;
Steam, display and the checked native files were unchanged. This verifies
the original refusal without a draw through the displayed-pack centre. The
[drink-measurement record](../../evidence/acceptance/drink-measurement-destructive-use-action-20261024-a.md)
covers a separate historical refusal for non-injectable refills.

### Supported draw and controls

On game build `26666273`, Debug `0.1.0+71716de0151a48a2ac9e0ddf2140d4b19f53b2ce`,
`blood-08` repeated the Players-tab and native release path. Setup staged the
held bag, not the release decision. Each accepted draw had one host result;
the bag's native state and kernel row agreed and kept the same carried owner.

| Operator → donor | Bag ml | Donor blood at commit | Donor's native readback |
| --- | ---: | ---: | ---: |
| Host → conscious member | 0 → 750 | 100.000 → 70.000 | 70.028 |
| Member → conscious host | 250 → 750 | 100.000 → 80.000 | 80.021 |
| Host → living unconscious member | 0 → 750 | 71.350 → 41.350 | 41.373, still alive and unconscious |
| Host → member, full bag | 750 → 750 | No draw result; named refusal | 70.827 → 70.891 (normal drift) |

The unconscious fixture staged brain health and consciousness at 24, and read
back `alive=true`, `conscious=false` on the donor and the host's saved row.
The native self-use control called `Body.UseItem` on a local empty bag: 0 → 750
ml, blood 81.129 → 51.137. Separately, `blood-09` passed `medical-injection`
in 9.9 s: 20 ml via the wound view, patient opiate 0 → 83.892, blood stayed at
100, one member warning and no errors. Both runs closed their own clients and
listeners and left Steam, display and the checked native files unchanged.
`blood-08` took 127.3 s through cleanup.

On the same game build and Debug `0.1.0+ab0f8afd2a8e5dd1f9ca86c1a4915c0d8f3a9f4a`,
`blood-12` exercised `bloodbaghuman` through the same centre release. The host's
empty bag `1086626725889` filled to 750 ml, stayed with the host and committed
the member's blood from 100.000 to 70.000 (native readback 70.005). In the reverse
direction, the bag `13100143955` started inside the member's duffel. The fixture
set a per-item limit of 0.500; the bag weighed 0.100 empty and 1.250 after the
draw. The host committed blood 100.000 → 70.000 (native readback 70.007), and
that same bag changed from Contained to World with 750 ml. Each client saw one
unparented instance of it on the ground. A host warning in the ejection window
reported the duffel contents changing on the next snapshot; neither release
window logged errors. Cleanup completed in 94.9 s and left Steam, display and
the checked native files unchanged. These checks did not cover Steam transport
or the separate total-container-weight limit.

### Registered Release regression

`rc-06` used game `26666273` and Release `0.1.0+30db1de64dcaa8dab7fbe4da6785c8ea7ca8ad30` from the candidate ZIP (SHA-256 `D7072A3012C810DF3B19D2EEBE4B6D8AEC5FC60F7F0CD0F2CCFB23BCB2D3056C`). All nine core cases and five focused cases passed on boxed IP-direct clients: `medical-chart`, `medical-injection`, `medical-blood-draw`, `remote-backpack-refresh` and `remote-backpack-nested`. The suite took 280.4 s, or 335.7 s through cleanup. Both clients logged zero errors (89 host and 146 member warnings, including 15 and 2 outside the cases). Clients and listeners closed; Steam, display and the checked native files matched the baseline.

The registered [blood-draw case](../../../tests/CasualtiesUnknownOnline.AcceptanceSuite/Cases/MedicalBloodDrawCase.cs) took 16.6 s with 2 warnings per client. It opens the actual Players control, positions the virtual pointer before staging pickup, confirms the live centre predicate, then runs the native release. The same carried bag filled from 0 or 250 to 750 ml. The host settled the two donor readings at 70 and 80 (native 70.059 and 80.058); neither draw changed the operator's blood beyond the fixture tolerance. This is not a physical-input replay or a Steam check. The earlier rows cover full bags, unconscious donors and other bag variants separately. `milestone-identity-recheck-01` repeated the registered draw on `f633fdfd7` (14.4 s case time, no errors). Both directions passed after the lab and injection cases in that run. This retest does not establish what caused the earlier native blood drift or the missed close of the backpack panel.

## Embedded cargo on the wound chart

In 1.0.2 the chart renders `cargoImage.enabled = this.body.hasCargo`
(`WoundView.cs:426–437`) and derives the return-to-base text from the same flag
(`WoundView.cs:574–584`). That image is not a surgery control. The lab device
starts `new CargoMinigame(PlayerCamera.main.body.limbs[2])`
(`SurgicalDeviceBehavior.cs:8–15`) after the local escape sequence enables it
(`EndLabScript.cs:180–196`). Extraction calls `Minigame.game.body.RemoveCargo()`
(`CargoMinigame.cs:85–103`); the native device does not take a teammate target.
Shared travel and retention have their [own evidence](../../backlog/done/1.0-cargo-pod-advances-a-guest-alone.md).

On game build `26666273` and Debug `0.1.0+71716de0151a48a2ac9e0ddf2140d4b19f53b2ce`,
`cargo-04` staged native implantation on each owner's body in turn. Both viewers
opened the actual Players-tab medical control. The owner and the viewer's received
snapshot read cargo present; the chart copy and its image both read false. The
viewer did not own cargo and the chart was on the remote display-only body.

On Debug `0.1.0+ab0f8afd2a8e5dd1f9ca86c1a4915c0d8f3a9f4a`, the existing snapshot
projection fills the display body's flag. In `cargo-05`, both viewers read the
flag and image as true, and both frames show the abdominal marker and native
return-to-base text. Staging native removal on the owner's side cleared the flag
and the image without reopening either chart. No surgery minigame opened, and
neither viewer's own cargo state changed. The fixture used the native body methods
for setup, not the Blue Heart cutscene or lab-device interaction. Baseline and
candidate took 87.6 and 83.8 s through cleanup.

In `cargo-06`, the registered `medical-chart` and `medical-injection` both passed,
including appearance and live clearing in the same chart (9.1 and 9.9 s in case,
90.2 s through cleanup). Case warnings were host/member 7/0 and 0/0 respectively;
outside-case warnings were 1/1. No errors were recorded. All three runs closed their
own clients and listeners and left Steam, display and the checked native files
unchanged. These are boxed IP results, not Steam or a new surgery path.

## Prosthesis repair in 1.0.2

Both repair branches in `ProsthesisRepairMinigame.Update` clamp material condition to zero
when a successful patch leaves 0.02 or less. On Debug `8bdad1345` and game build `26666273`,
the fixture placed a native patch over a hole. A wood cube starting at 0.12 retained
condition 0.0215. One starting at 0.1175 reached zero. Both repairs raised muscle health from
72 to 77 on the staged 20-hole layout.

In multiplayer the operator runs the repair minigame from the teammate's wound view.
Each accepted patch spends the material once and updates the patient's selected prosthesis.
The [remote repair record](../../backlog/done/1.0-remote-prosthetic-repair.md) verifies
both operator roles, both sides of the material cutoff and either participant leaving.

[`medical-peo`](../../../tests/CasualtiesUnknownOnline.AcceptanceSuite/Cases/MedicalPeoCase.cs) passed
on game `27388784`, CUO `0.1.0+c50131312f0416743728483814e337c042cc3e6a` in `coop-parity-20261215-aa`.
Shared setup took 2.3 s and the case took 30.3 s with no case setup. Host and guest logged 3 and 4
warnings respectively and zero errors. Each operator dropped a titanium sheet on the teammate's
wound chart and placed one native patch on a 20-hole PEO (`Item.cs:888-901`). Limb 3 went from
70 to 75 muscle health in both directions. The host's 11.75% sheet reached the 1.9% remainder
and disappeared. The guest's 12% sheet stayed in hand at 2.15%. Both replicas agreed on each item.

### Prosthesis after Continue

On Debug `8bdad1345`, the host fitted a native peg on limb 3 and saved at muscle health 72.
The character archive kept that health and dropped the prosthesis. After Continue the live
limb's prosthetic flag, repair layout and native overlay were all cleared.

The character copy now retains the prosthetic fields. Local restoration and remote rendering
apply the same native state, including the patch layout, break drop and overlay. Older rows
with a built-in prosthetic identity use the game's corresponding repair and appearance defaults.

On Debug `543bb14f2` and game build `26666273`, the boxed IP run
`prosthesis-continue-fixed-20261130-01` took 57.3 s through cleanup. The archive carried the
limb 3 peg with muscle health 72, the 10-hole layout, the wood-scraps drop and the peg overlay.
After Continue the host's limb and the guest's view both reported those values and an active
overlay. Applying a native repair patch to the restored limb raised muscle health to 82 and
reduced the wood cube from 0.1175 to zero condition.

On the same build, `spectator-presentation`, `prosthetic` and `save-continue` all passed
in 91.1 s of registered suite time. The case windows recorded 37 host warnings,
35 guest warnings and zero errors.

## Not covered here

- The exact drug list and their per-item effects (adrenaline, opiates, antibiotics, painkillers): the catalogue lives
  in `Item.cs`'s item table; this page reads the body's rules, not every item's numbers.
- The wound window's icon layout and the health panel's layout: `docs/design/surfaces/` covers the mod's surfaces;
  the game's own window geometry is not mapped yet.
- Multiplayer-specific injury timing (who sees the wound first, how the host orders two simultaneous treatments):
  covered by the mod's design pages, not by the game.
