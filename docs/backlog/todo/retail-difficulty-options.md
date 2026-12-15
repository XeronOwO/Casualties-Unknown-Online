# Retail difficulty options

- Status: Todo
- Priority: Medium
- Category: Run settings

Add individual difficulty switches to the native run settings and presets. Keep only changes that
materially alter danger recognition, survival, uncertainty or the cost of failure. The owner will
review the proposed switches and preset assignments below before implementation.

## Design

`docs/design/game/ui-and-settings.md` describes how presets supply the native settings table.
Follow `docs/design/model/authority-and-judgement.md` when applying it. The host controls the
shared environment and each player resolves the effects on their own body and screen.

## Work

- [ ] Confirm the selected rules, preset assignments and mode-specific exceptions.
- [ ] Add the selected switches to the native custom panel with English and Chinese text.
- [ ] Apply the resolved settings to shared world generation and each player's native decisions.
- [ ] Verify preset switching, manual overrides, host and guest views, Continue and late join.

## Comparison boundary

The December 15 comparison used dnSpyEx exports and local Unity assets. Demo 7.0.1 is the last
local demo. The release 1.0 source archive helps date changes. Only notes were available for 1.0.1,
so a difference between two builds does not establish the exact intermediate patch that shipped it.

| Game | Steam build | SHA-256 of Assembly-CSharp.dll |
|---|---|---|
| Demo 7.0.1 | 24774057 | `FD0AD2851F6BAE4AB2589634643B92E16696C0E36F090BDD3F4C41E8F1C97095` |
| 1.0.2 | 26666273 | `48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1` |
| 1.1.0 | 27388784 | `5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773` |

## Normal and Desolate candidates

Keep native reaction time and health rules. Each option removes one source of information.

| Option | Observed difference and proposed scope | Tradeoff |
|---|---|---|
| Directional warning | Retail `SoundCannon.Update` requests `PlayerCamera.WarnSoundCannon`. Hide the direction cue while retaining the charge sound, five-second charge and separate five-second entry gate. `Body` can also draw a false warning. Apply the same display rule to both. | Hearing becomes more important. Leaving only false warnings would reveal them. |
| Electrical cues | Retail `CoilScript` plays particles while ready and `CrystalElectric.Start` creates a Tesla effect. Hide the idle cues only. Preserve discharge feedback and the cooldown in `OnWillRenderObject`. | The player must identify the object before contact. Recheck visibility in dark areas. |
| Medical readings | `WoundView` now shows venom and opiate readings and fills the radiation icon. Retain symptoms and the old icon. Remove the additional quantitative displays on self and assisted examinations. | Treatment involves more uncertainty. Test whether a teammate's view leaks exact values. |
| Early survival warnings | `MoodleManager` hunger stages moved from 75/50/35/15 to 80/60/40/17.5 before the native multiplier. Thirst went from 75/55/35/20 to 75/60/40/20. Restore the former warning thresholds together. | Less notice of depletion with identical actual consumption. |

## Additional Desolate candidates

| Option | Observed difference and proposed scope | Tradeoff |
|---|---|---|
| Concealed hazards | Restore the earlier draw relationships in the asset table below. | Cover can hide a threat completely. Test actual overlaps before selecting this default. |
| First-layer fog | 1.1.0 sets `FoggyModifier(0).hideOnFirstLayer`. Allow fog in the host's first-layer pool at the native modifier chance. Keep the other exclusions. | Visibility can be poor before anyone has supplies. |
| Arrival protection | 1.1.0 adds 10 to `Limb.GetArmorReduction` for five seconds after generation. Remove only that term. Keep safe spawn geometry, loading and input guards. | Early damage is more expensive. Check a slow joiner can already move when exposed. |
| Late last stand | 1.1.0 `Body.TryLastStand` guarantees the roll from depth 8 (layer 9). Retain the happiness roll instead. Preserve eligibility, attempt limits and the permanent-addiction fix. | A late mistake can end a run. The earlier reduction of dirt by 50 on success is a separate recovery benefit. |
| Exhaustion under stress | Retail `Body` floors energy at 10 above 50 current adrenaline and scales stamina recovery by `1 + 0.004 * current adrenaline`. Remove those two benefits. | Collapse during an escape becomes possible. Pressure coefficients also fell from 0.20/0.55 to 0.15/0.35. Their effects run both ways, so leave them separate. |
| Earlier neurological symptoms | Demo used the below-95 brain health gate. Retail adds effect-specific gates at 93.5, 90, 82 and 80. Earlier onset would affect perception and control. | Preserve `braindamagefx`, blocked input and accessibility choices. |
| Amputation cost | `AmputationMinigame` increased progress per horizontal movement from 0.00005 to 0.00007 and reduced pain/bleeding factors from 0.5/0.5 to 0.4/0.3. Remaining bleeding multiplier fell from 0.5 to 0.3 and trauma relief rose from 20 to 30. | A longer procedure also compounds loss. Test self and assisted treatment together. Preserve retail limb eligibility and prostheses. |
| Antivenom effect | `Liquids` changed the venom reduction coefficient from 40 to 60 for the same quantity. | The former value raises resource pressure after poisoning. Keep the same consumption and transfer rules. |

## Asset evidence

Matched `SpriteRenderer` components by object and transform path in `resources.assets`, including
nested instances. All rows below use sorting layer ID 0. Values are serialized sorting orders.

| Object | Demo / 1.0.2 | 1.1.0 |
|---|---:|---:|
| `jumppad`, `landmine`, `gunmine`, `sawblade` | 0 | 251 |
| `barbedwirefence` | 0 | 20 |
| `drybush`, `crimsonbush` | 500 | 250 |
| `animalcorpse` | 1100 | 250 |
| `sandvinehook`, `sandvinerope` | 5 | 5 |
| `spicevine` | -30 | -30 |
| `beartrap` | 2000 | 2000 |
| `coil`, `cactus`, `spikestabber`, `glassshards` | 0 | 0 |

The 251 group crosses the 250 cover. The fence crosses the sand vines but stays below the bushes.
Check `LongCorridor/sawblade` and `EndLab/DOSPAWN/sawblade` as well as root prefabs. Compare the
same scene and camera on both clients, including a restored object. A serialized order alone cannot
prove a visible pixel. Limit changes to the verified pairs to avoid shifting unrelated scenery.

| Asset | SHA-256 of resources.assets |
|---|---|
| Demo | `C7421A32FBEA40C892468D585AF13332F681012C93228922F17FC513F9E3B208` |
| 1.0.2 | `81A5F55001875F37D450197151D7B0D3B349E70C47A5ADEB0006F9DC4744DF64` |
| 1.1.0 | `784192CF84F3CA47C5A11C686A4AFD8917E0FE6693BD7FCDFB5D09C53AF061DC` |

## Separate decisions

- Unchipped now reveals fractures and dislocations. Its radiation deadline is disabled in
  `WorldGeneration.Update` below depth 9. Consider diagnosis and time pressure independently,
  preserving the mode's ending. Both are irrelevant outside this mode.
- Prosthesis repair tolerance went from 20 pixels in 1.0.2 to 30 times canvas scale in 1.1.0.
  A tighter setting must retain scaling. Compare two resolutions before attributing a difficulty change.
- 1.1.0 cactus contact trades forced ragdoll for embedded spines. A prosthesis consumes a glass
  shard with wear but no embedded glass. Both shift costs between injury types. Keep retail for now.
- The retail earthquake check includes a 10% instant event. Keep the native interval control.
  Layer 5 already has `eldercount` (Normal 3, Relaxed 2, Paradise 1, Desolate 4).
- Preserve protections against spawning in liquid, on hazardous terrain, beneath an immediate
  falling obstacle or inside a cactus, and against unavoidable close spawns and edge teleports.
  The 1.0.1 terrain and teleport changes have release-note attribution only. Keep quest progression
  and save recovery safeguards even on Desolate.

## Preset and multiplayer proposal

Use the existing right-hand custom panel with native dividers for warning cues, environment and
survival. Give each row a short consequence and a visible state. A preset fills the rows once.
Manual edits remain in effect until the next explicit preset selection. Keep the stock menu layout.

`PreRunScript.ApplyPreset` starts with Normal and overlays a partial dictionary. Write every selected
option explicitly for every preset, including all off for Relaxed and Paradise. Keep Unchipped and
Endless at retail until selected separately. Check switching Desolate to Relaxed, Normal to Paradise,
and manual edits to Continue. A host starting without opening the menu must resolve the same Normal
values in `WorldParamsService.CaptureAtEntry`. Save and distribute the resolved values. Rejoining
clients must receive those values before generation or any body decision. The host owns the world
roll, each owner applies its native body effects once, and observers only render the result.
