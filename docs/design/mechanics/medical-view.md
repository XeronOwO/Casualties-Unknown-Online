# Medical view: treating another player's body

Opening a teammate's wound view, choosing a limb, and applying treatment to it.

## What the player does

Right-click a teammate and open the chart, or hold a dressing, tool or medicine
over the body and choose the right half of the [wheel](../surfaces/drag-cue.md).
The item can come from the patient's own accessible inventory, including a bag.
Select the injured limb and complete the usual gesture. The patient sees the
result and the supply holder sees the cost, even when both are the same player.

## What the game itself does

The wound view's release is the native call site for the wound actions: the game's own limb action runs against the
selected limb of the viewed body. An injection is not a wound action: it runs the game's own injection path through a
medical operation the two clients perform together, which is why the drag gesture refuses it.

## Rules and states

- **Which family needs a responsive patient is the FAMILY's rule, and the code states it once**:
  `src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/MedicalTargetBodyValidator.cs` requires a responsive target
  only for `Injection` and `Shrapnel` ("a responsive patient is per family, because the rule is the family's"), refuses a
  dead body for every family, and notes that relocation, defibrillation and amputation are exactly what an unresponsive body
  needs. `ItemUseTargetPolicy.cs` mirrors it for the item families: only `Drink` and `SolidFood` need a conscious target, and
  no item family is the defibrillator.

- The view belongs to the VIEWED body: the panel shows the patient's limbs, not the viewer's, and its identity header
  carries the VIEWED player's data. The accepted record names the trap and the fix: "nothing rewrites it afterwards —
  `WoundView.UpdateView` never touches the two labels — so a remote medical focus that does not take the header over keeps
  the VIEWER's identity over the viewed player's body"; the user's ruling is that the header shows the viewed player's own
  data.
- The local-only controls are hidden while a remote focus is open — "the nap control (`WoundView.napbutton` with its
  `sleepImage` state icon), the workout list (`WoundView.workoutList`) and the HUD main/off-hand switch control
  (`PlayerCamera.handSwapImage`)" — because "a remote medical focus is a READ-ONLY view of another player's body".
- The selected limb is the one every wound action applies to; an action that names no limb is refused rather than
  applied to a guess.
- A topical applies a measured dose to the selected limb; a limb tool runs the item's own limb action; a bandage or
  splint starts the item's own minigame.
- Each completed step of a wrap earns treatment only on the selected limb. A new bandage
  has 12 turns of 18 steps each. The first turn triggers feedback while most of the roll
  is still available. Each step adds 45/216 units of dressing. While any remains, the
  native limb spends 1.25 units per second on top of natural clotting. Interrupting a wrap
  leaves the remaining roll available.
- During self-care the body owner counts actual additions to each limb, including those
  already spent before the next character report. The host advances the remaining amount
  on the same simulation that owns bleeding. Injury updates and regular reports share the
  count. Late reports with a lower count cannot rewind it or replenish spent treatment.
  Restoring a character restores the count along with the wound. A caregiver
  works on the display body. The host charges only the stock left for each accepted
  step and sends that portion to the patient, who applies it to the live wound. Replacing
  the whole body on each step would rewind natural recovery between reports.
- Before preserving the host values, compare each complete pair of readings for blood
  volume, total loss rate and individual wounds. Log every difference beyond tolerance
  with the inputs that can explain it. A later matching report confirms recovery only
  if it covers the previously sampled limbs on the same member in the same session.
- A prosthetic repair opens the native patch minigame for the operator. The host keeps the
  material claim, checks each patch against the current held item and publishes the result
  to the patient. Leaving the operation preserves completed patches and their material cost.
  See the [remote repair record](../../backlog/done/1.0-remote-prosthetic-repair.md).
- **A removal takes the component OFF the body.** Removing a limb component is not only a flag: the component itself must be
  taken off the target's own body on every surface, which is the defect the record closes ("A removed limb component is
  never taken off the target's own body", fixed in `7c5646bd` and accepted with rows 1-6).
- **A state that names no kind is refused, not guessed.** An operation state whose kind is missing must not be read as an
  injection: the recorded defect is "A medical operation state that names no kind is read as an injection", and the rule it
  leaves is that a state carries its kind explicitly and an unnamed one is refused by name.
- **The numbers the panel shows are the game's own scale, and its "badly off" answer is one predicate.**
  `Body.cs:3872-4161` starts a body at `bloodVolume = 100f`, `hunger = 100f`, `thirst = 100f`, `energy = 100f` and
  `consciousness = 100f` — one 0-100 scale for all five, with `happiness`, `sicknessAmount`, `radiationSickness`, `painShock`
  and `temperature` beside them. The game answers "how badly off is this body" with `isCriticallyDying`
  (`Body.cs:330-340`): "`(totalBleedSpeed > 0.02f && bloodVolume < 30f) || bloodOxygen < 50f || (hunger < 0f &&
  limbs[0].muscleHealth < 25f) || septicShock > 82.5f || temperature < 27f || temperature > 41.5f || fibrillationProgress >
  60f || inCardiacArrest || bloodPressure < 70f`" — and with a separate, earlier `isDying` (`Body.cs:320-330`) that judges
  bleeding out by RATE first and volume second (`totalBleedSpeed > 0.134f || (totalBleedSpeed > 0.02f && bloodVolume < 40f) ||
  !breathing || …`). A CUO panel that invents its own thresholds is a different game.
- **A limb's bleeding is the body's, summed, and a tourniquet zeroes its own chain.**
  `Limb.cs` gives one limb `skinHealth = 100f`, `muscleHealth = 100f`, `dislocated`, `broken`, `dismembered`,
  `infectionAmount`, `pain` and `bleedAmount`, with `totalBleedAmount => bleedAmount * (blockedBleeding ? 0 : 1)`; `Body.cs`
  then sums `totalBleedSpeed += limb.bleedAmount * limb.bleedSpeedMult * (limb.blockedBleeding ? 0f : 1f)`. A tourniquet blocks
  "the limb it is on and every limb further from the heart" (`TourniquetScript.GetLowerLimbs`), which is why one item can stop a
  whole distal chain.
- **Disfigurement and eye loss are the game's own damage blocks, and a run setting can switch them off.**
  `Body.RemoveEye()` (`Body.cs:1135-1158`) returns at once unless `WorldGeneration.GetRunSettingBool("disfigurement")`; on the
  first call it sets `eyeGone`, `limbs[0].pain = 100f`, `limbs[0].bleedAmount += 20f`, `traumaAmount += 35f`, and the second
  call sets `bothEyesGone`. `Body.Disfigure()` (`Body.cs:1211-1232`) is gated the same way and, when it fires, plays the `gore`
  and `disfigure` sounds, picks a random `disfiguredIndex`, and adds `limbs[0].bleedAmount += 5f`, `limbs[0].skinHealth -= 50f`,
  `limbs[0].pain = 100f`, `traumaAmount += 50f`, `eyeScareTime = 20f`, `consciousness = 30f`, `shock = 100f`.
- **A terminal fact is a named latch, per limb and per body.**
  `src/CasualtiesUnknownOnline.Protocol/Wire/WirePlayerLimbState.cs` carries `Broken`, `Dismembered` and `Dislocated` for one
  limb, and `WirePlayerBodyTerminalState.cs` carries `Disfigured`, `EyeGone`, `BothEyesGone` and `HasPulmonaryEmbolism` for
  the body — so a latch the game sets is a field on the wire, never a value a reader re-derives.
- **Relocating a joint is a repeated drag with a pain ceiling and a wrong-tool penalty.**
  `DislocationMinigame.cs:55-90`: a hit is refused while "`limb.body.averagePain > 75f`" or the bone is still moving fast
  (velocity above 60) or the hand is not clicking; with a WRENCH each hit adds `handVelocity * 24f` to the bone and
  `Random.Range(4f, 10f)` pain, while with bare hands it adds `handVelocity * Random.Range(0.7f, 1.3f) * 20f` and
  `Random.Range(15f, 24f)` pain — and a `Random.value > 0.995f` roll BREAKS the bone. Success is positional:
  `dislocationTimer` is the bone's distance from its seat expressed as a percentage, and when it drops "`< 3f`" the limb is
  undis­located and the minigame ends; above 75 pain the readout reads `toomuchpain` and nothing happens.
  The standard wrench works on a dislocated organic or prosthetic joint; the makeshift wrench works only on a
  dislocated prosthetic joint (`Item.cs:5333-5338,5379-5384`, retail 1.0.2). The host verifies the named tool, and
  the patient checks its own joint before a remote operation starts.
- **On retail 1.0.2 an extremity need not be infected to be amputated.** `Item.DoAmputate` (`Item.cs:7954-7969`) admits
  `Array.IndexOf<Limb>(limb.body.limbs, limb) > 2`; wound-view application rejects a missing limb, and `Limb.Dismember`
  also protects vital limbs, the head and abdomen. A fitted prosthesis takes the immediate `Dismember()` branch, followed by
  `bleedAmount -= 10f` on each directly connected limb. In the remote view the patient checks the live attachment, waits for
  the host's grant, then runs that immediate native removal on their own body. The operator does not see a saw for it. Only
  an organic limb opens the sawing minigame; the current remote organic path still has the legacy infection gate.
- **The saw follows a band that moves down with the cut.** In `AmputationMinigame.cs:34-50,69-111`, cutting means
  `handPos.y <= maxHandPos + 10f`, where `maxHandPos` moves from 120 to −380. `PhysicsUpdate` clamps the hand to the band
  and adds `Abs(handVelocity.x) * 7E-05f` to cut progress. Separately the render update raises the operator's adrenaline
  to at least 60 and applies motion × frame time to skin and muscle, × 0.4 to pain and × 0.3 to bleeding.
- **A completed organic cut also treats the surviving adjacent tissue.** At progress ≥1 the native minigame dismembers the
  limb. For each directly connected limb that remains, it clears infection, calls `SetDisinfect(300f)`, multiplies bleeding
  by 0.3, and sets muscle to 100 and skin to 66. The patient loses 30 trauma after the native dismemberment step.
- **A blinded player is given light: the game's ambient light is a run setting, and `bothEyesGone` overrides it upward.**
  `WorldGeneration.UpdateAmbientLight` (`WorldGeneration.cs:992-1010`): `ambientlight` 1 sets `0.12f`, 2 sets `0.4f`, anything
  else `0f`, and then "`if (ConsoleScript.instance.fullBright || this.body.bothEyesGone)`" forces `0.7f` — the game's own mercy
  for a player who cannot see, and the reason a CUO lighting rule must not fight it.
- **Sepsis is a slow accumulator fed by total infection, and the run setting scales it.** `Body.cs:2809-2845`: the body sums its
  limbs' `infectionAmount`; above `100f` total it adds
  `septicShock += dt * num * 0.00028f * GetRunSettingFloat("infections…")` capped at `100f`, and below it
  `septicShock -= dt * 0.07f` back to zero — so a treated body recovers and an untreated one slides toward the `82.5f` line in
  `isCriticallyDying`.
- **The wound view has three gates before any item acts, and a fixed ladder for its special button.**
  `PlayerCamera.ApplyWoundItem` (`PlayerCamera.cs:739-760`) refuses a DISMEMBERED limb outright, then refuses with the
  `alerttoounhappy` line while the patient is below the medical cutoff and the item does not set `ignoreDepression`, and only
  then requires `conscious` and `ActuallyUsableOnLimb(item)`; a passing item runs `useLimbAction`, and a liquid container is the
  fallback (`ApplyToLimb(limb, 100f)`) rather than a limb action. `WoundSpecialAction` (`:762-800`) is a ladder over the
  selected limb — a tourniquet comes off, else shrapnel starts the shrapnel minigame, then a splint comes off, else a dislocation
  starts the relocation minigame — with every branch behind `body.allowUseItem` and `conscious`.
- **The "medical cutoff" is happiness, and it is two different numbers.** `Body.aboveMedicalCutoff` (`Body.cs:223-227`) is
  "`totalHappiness > -75f`", while `allowUseItem` (`:233-240`) is `totalHappiness > -20f || Random.value >=
  depressionChanceCurve.Evaluate(totalHappiness)` — so a badly unhappy patient refuses treatment at minus seventy-five, and a
  merely unhappy one starts losing item use on a roll at minus twenty. `totalHappiness` itself is
  `Mathf.Clamp(happiness - ((happiness < -50f) ? (totalBleedSpeed * 15f) : 0f)…)`, so bleeding makes an already sad body sadder.
- **Pain does not stay put: it accumulates into trauma and shock at fixed rates.** `Body.cs:2825-2870`:
  `traumaAmount += averagePain * dt * 0.0034f` and `painShock += dt / 30f` while the pain is untreated — which is why an
  untreated injury slides toward the shock line (`septicShock > 82.5f` is only one of the ways `isCriticallyDying` turns true)
  instead of sitting at a fixed pain number.
- A dead body cannot be treated; a treatment applied to a body that dies mid-action is resolved by the affected side.

## Refusals

| Condition | The player reads |
|---|---|
| the item cannot be applied to a wound | `refusal.cpr_needs_the_patients_body` |
| the supply disappeared or access changed | `refusal.supply_unavailable` |
| no patient is selected | `refusal.no_patient_selected` |
| the item has no identity | `refusal.item_has_no_network_identity` |
| an injectable was dragged instead of opened | `refusal.injection_goes_through_the_medical_view` |
| a topical arrived without the wound view's limb | `refusal.topical_needs_the_wound_views_limb` |
| a limb tool arrived without a limb | `refusal.limb_tool_needs_the_medical_views_limb` |
| the named limb or slot is unavailable | `refusal.slot_unavailable` |

## Who judges

The host checks the operator, patient, supply holder and item instance. The
patient's client applies body effects. The operator controls the procedure.
Recheck borrowed supplies during treatment and settlement. Movement out of
reach, loss of access, an exhausted item or a different holder must not charge
another item. Keep the current inventory when saving a patient who supplied
the treatment.

## What travels

The start request, session state and settlement distinguish the operator from
the holder. A zero supply holder on a request means the operator supplies it.
The item's network identity binds progress and cancellation to the same item.

Each accepted injection increment carries the actual mixture and remaining item state. Only the patient applies
the effect. The first increment and the terminal result prompt full reports, including on cancellation. Between
them the regular body stream carries the patient's progress. The terminal message can carry the last known body
for diagnostics. Replaying that older state would undo the patient's last effect.

For shrapnel, the operator sends the grab before a slip even if both happen in one native update
(`ShrapnelMinigame.cs:88-133`, build `27388784`). The host checks who holds the piece and derives
the damage once. A slip releases the piece in place. Only a held piece reaching the removal line
leaves the limb. The final lift completes the shared operation on the host. An operator who exits
with pieces remaining sends a separate leave request. See the [two-client control](../../backlog/done/retail-multiplayer-audit.md#retail-effects-and-medical-controls).

## What the player sees and hears

The wound view shows the patient's wounds and the item being applied, with the game's own minigame for a bandage or
splint and the game's own sounds; the patient sees their own body react to the treatment.

## Chip surgery

A patient can toggle the native personal medical view and inventory throughout
a Casualties Craft chip operation. The table retains control of movement and
tool use. Its host reservation excludes both ends of a carry. Observers use
the occupied table to pose the corresponding body until the operation ends,
even after an interrupted visit to the same table. Other players keep their
own controls.

## Records

`../../architecture/surfaces.md` (medical view row), decisions 184 and 246. Accepted:
`../../backlog/done/remote-player-medical-panel.md`, `done/remote-medical-panel-alarm-follows-viewed-player.md`,
`done/remote-medical-panel-header-shows-viewer-identity.md`,
`done/remote-fentanyl-injection-and-medical-panel-desync.md`.

## Gaps

- The exact per-treatment costs and thresholds (what a bandage, splint, topical or injection costs the patient and the
  operator) are not yet recorded here; the game's own tables hold them.
- The [loaded rebuilder](../../backlog/done/1.0-remote-loaded-flesh-rebuilder.md) and
  [shrapnel procedures](../../backlog/done/remote-medical-stage-2-shrapnel-multiplayer.md)
  have separate verification records. Recheck them when their native procedures change.
