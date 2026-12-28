# Retail difficulty options

- Status: Done
- Priority: Medium
- Category: Run settings

Give players individual challenge switches in the native run settings for changes that
make the game easier. Keep ordinary content updates independent of those switches.

The [cannon warning correction](../in-progress/sonic-cannon-direction-cue-leaks-authenticity.md) supersedes the original exception for hallucinations below. The measurements describe the earlier build.

## Design

`docs/design/game/ui-and-settings.md` describes how presets supply the native settings table.
Follow `docs/design/model/authority-and-judgement.md` when applying it. The host controls the
shared environment and each player resolves the effects on their own body and screen.

## Work

- [x] Narrow the options to the owner's selections and check which layers lost fog.
- [x] Confirm preset assignments against the native preset values.
- [x] Add the selected switches to the native custom panel with English and Chinese text.
- [x] Apply the resolved settings to shared world generation and each player's native decisions.
- [x] Verify preset switching, manual overrides, host and guest views, Continue and late join.

## Comparison boundary

The December 15 comparison used dnSpyEx exports and local Unity assets. Demo 7.0.1 is the last
local demo. The release 1.0 source archive helps date changes. Only notes were available for 1.0.1,
so a difference between two builds does not establish the exact intermediate patch that shipped it.

| Game | Steam build | SHA-256 of Assembly-CSharp.dll |
|---|---|---|
| Demo 7.0.1 | 24774057 | `FD0AD2851F6BAE4AB2589634643B92E16696C0E36F090BDD3F4C41E8F1C97095` |
| 1.0.2 | 26666273 | `48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1` |
| 1.1.0 | 27388784 | `5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773` |

## Selected challenges

The numbers refer to the owner's review, not to labels shown in the game. A check always opts into
the named challenge. An unchecked row always uses the installed game's behavior. Restore the named
consequence, not an entire version of a mechanic.

| Choice | Change observed | Scope when checked |
|---|---|---|
| 01 Real cannon direction | 1.0 added the direction cue to `SoundCannon.Update`. | Hide only the real cannon's cue. Keep charging audio, five-second charge and separate entry gate. Leave the hallucinated sound and direction in `Body` intact. A player who knows the rule can recognize a false arrow. |
| 05 Concealed hazards | 1.1.0 changed draw order across cover (table below). | Restore the affected overlaps, not trap counts, hitboxes or every object's sorting order. Verify actual cover on both clients, including restored objects. |
| 06 More fog-prone layers | 1.0 and 1.0.2 allowed fog on layers 1, 2 and 11. Only 1.1.0 flags `FoggyModifier` as hidden there. | Return fog to all three pools. Keep the host's native chance, other exclusions and layer 6's independent fog. Never force fog. |
| 08 Late last stand | 1.1.0 `Body.TryLastStand` guarantees the roll from depth 8 (layer 9). | Keep using the native happiness roll. Preserve eligibility, attempts, recovery and permanent addiction. |
| 11 Costlier amputation | 1.0 `AmputationMinigame` increased progress per movement from 0.00005 to 0.00007 and reduced pain/bleeding factors from 0.5/0.5 to 0.4/0.3. Remaining bleeding multiplier fell from 0.5 to 0.3 and trauma relief rose from 20 to 30. | Restore those five values for both self and assisted surgery. Preserve retail eligibility and prostheses. |
| 12 Weaker antivenom | 1.0 `Liquids` raised venom reduction per 50 ml injected from 40 to 60. | Return to 40 without changing consumption, transfer or drinking. |
| Extra: cactus knockdown | Through 1.0.2 contact caused knockdown. 1.1.0 embeds a spine instead. | Restore knockdown on contact in place of the new spine. Do not stack the injuries or repeatedly refresh knockdown while touching the same cactus. |

`WorldGeneration.FinishWorldGeneration` in 1.0 and 1.0.2 calls `ApplyLayerModifiers` at depth 10.
The restricted pool already covered depths 0, 1 and 10. Fog was eligible in that pool, so layer 11
lost fog after introduction. Demo only establishes the two early layers.

`CactusScript` used to set shock to 30 on collision entry and lose 30 health. The 1.1.0 stay callback
can hit every 0.5 seconds and costs the cactus 10 health per hit. Both versions knock the body back,
add 30 pain and 2 bleeding, and remove 10 skin health. A retained spine impedes natural clotting and
healing in `Limb`. Test initial contact, sustained contact, separation and re-entry independently.
Keep safe placement, the victim's authority over injury and a single shared report per actual hit.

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

## Outside this change

- Keep electrical effects (02), medical readouts (03), hunger and thirst warnings (04), and the
  five-second arrival armor (07). Keep adrenaline's energy floor and stamina recovery (09) and
  graduated brain injury symptoms (10). The latter two follow the owner's preference against a toggle.
- Keep Unchipped's fracture and dislocation indicators, radiation rules and ending.
- Prosthesis repair tolerance went from 20 pixels in 1.0.2 to 30 times canvas scale in 1.1.0.
  A tighter setting must retain scaling. Compare two resolutions before attributing a difficulty change.
- Keep prosthetic glass wear without embedding glass.
- The retail earthquake check includes a 10% instant event. Keep the native interval control.
  Layer 5 already has `eldercount` (Normal 3, Relaxed 2, Paradise 1, Desolate 4).
- Preserve protections against spawning in liquid, on hazardous terrain, beneath an immediate
  falling obstacle or inside a cactus, and against unavoidable close spawns and edge teleports.
  The 1.0.1 terrain and teleport changes have release-note attribution only. Keep quest progression
  and save recovery safeguards even on Desolate.

## Presets and multiplayer

Use one native divider for additional challenges in the right-hand custom panel. Name each row
after the effect of checking it. Use `RunSettingDisplay.SetAssociated` and its native `UITooltip`
for a plain-language explanation in English and Chinese, including important limits. Do not require
knowledge of earlier builds. A preset fills the rows once.
Manual edits remain in effect until the next explicit preset selection. Keep the stock menu layout.

Desolate checks all seven. The native `normal` preset (shown as **Tough** in English), Relaxed,
Paradise, Unchipped and Endless check none.
Choose the defaults for Unchipped and Endless by comparing their main settings with the other presets. Enable all challenges if they most closely match Desolate.
In build 27388784 both special presets retain 49 of Normal's 52 values. Unchipped sets its mode,
300 minutes and no supplies (the timed radiation check also excludes Unchipped). Endless sets its
mode, a 0.95 loot multiplier and a 0.06 trap increment on transition. Both start at 1/1 loot/traps,
40% modifier chance and 33% trader chance, versus Desolate's 0.4/1.5, 100% and 10%.

`PreRunScript.ApplyPreset` starts with Normal and overlays a partial dictionary. Write every selected
option explicitly for every preset. Check switching Desolate to Relaxed, Normal to Paradise,
and manual edits to Continue. A host starting without opening the menu must resolve the same Normal
values in `WorldParamsService.CaptureAtEntry`. Save and distribute the resolved values. Rejoining
clients must receive those values before generation or any body decision. The host owns the world
roll, each owner applies its native body effects once, and observers only render the result.

## Acceptance

Two-client IP runs on 2026-12-17 used retail 1.1.0, build 27388784 (assembly hash above), and
`0.1.0+1bb8ee98aaac0c067446f71abdab7c2f2efd2b0b` on both clients. These were focused cases,
not another full Steam audit. The solution built cleanly, 7,775 tests and 887 gates passed and
format verification exited successfully. `RunChallengeTests` checks preset changes, both language
tables, the native rule gates and cleanup. `OrganicAmputationResultTests` checks exposure and
completion against the host's rules, including rejection of the wrong bleeding values.

`challenges-20261217-a` through `-e` had 4.5, 2.9, 3.2, 4.7 and 3.6 s shared setup respectively.
Passing case times below include case setup, not shared setup. Warning counts are host/guest;
all case windows, including failed attempts, had zero errors. The offline guest's Steam startup
errors preceded the IP cases.

| Batch and case | Seconds | Warnings | Reading |
|---|---:|---:|---|
| A `run-settings` | 34.7 | 1/1 | Desolate plus a manual Endless mode setting kept `1111111` on both clients. The cannon charged without the real arrow (timer 0); a direct warning still set 5. One fixed saw stroke advanced 0.005, and the 50 ml callback removed 40 venom. |
| A `sawblade-contact`, B repeat | 27.6, 26.2 | 5/1, 3/1 | Contact passed on both runs, including the Desolate world preceding the retail cactus case. |
| A `medical-injection`, `barbedwirefence-contact`, `jumppad-contact` | 23.2, 8.8, 9.4 | 3/0, 0/0, 0/0 | Standard injection and contact regressions, not a remote antivenom test. |
| B `cactus-contact` | 37.9 | 0/0 | Retail guest stayed standing. Spine count went 1, 0 after extraction, then 1 on re-entry; cactus health went 100, 90, 80. Each hit reached the host once. |
| C `retail-layer-5` | 115.0 | 6/3 | Both saw one spike activation and then its removal. Both saw zero copies and zero new plays after Continue. Saved and immediately restored ground IDs matched (653); both later counted 654. |
| C `retail-layer-9`, `retail-layer-9-desolate` | 95.4, 78.5 | 8/5, 8/2 | Both clients recognized both players and their two distinct held IDs throughout. Saved and immediately restored ground ID sets matched (157 and 96); after rejoin both counted 156 and 95 respectively, with no missing, duplicate or unknown drops. At zero chance the ordinary guest got 300 s and 40 opiate; Desolate recorded an attempt without revival. |
| E `extra-challenges` | 93.3 | 7/5 | Both native menus made nine preset selections across six presets. Scripted toggle changes selected Custom and all seven labels returned tooltip text. Only concealment was on (`0100000`) before and after Continue and rejoin, despite selecting Desolate in between. Both saw a 5 s real cue, 0.007 progress and 60 venom removed. |

In A the Desolate guest fell, took about 30 shock and lost 10 skin health without a spine.
Cactus health went from 100 to 70 and stayed there through a second reading 1.39 s later.
The host received and applied one hit and remained unhurt. The separate retail spine case failed
in A because it inherited Desolate. It now checks the rule and starts a fresh retail run if needed.

The concealed-trap probe reads the live stock jump-pad sprite order and independently renders the
actual jump-pad and bush sprites using the game's renderer on each client. Before and after Continue,
both copies retained the same generated pad identity. Its checked order was 249 below the cover at
250, while retail is 251 above it. In E the bush won 394/395 and 401/401 overlap pixels before
Continue (host and guest), then 385/385 and 391/403. Retail order exposed the pad at every sample.
This is an isolated two-sprite comparison, not a full-scene capture of every trap or nested blade.

The first two probes misclassified the clear colour or required exact equality across render passes.
C measured a staged mine below the bush on both clients but failed looking for it after Continue:
the session's runtime creation table is reset. D followed a generated pad instead, exposing a blank
sample on rejoin and blended edges. The final probe waits for at least 64 distinguishable pixels,
checks the order change and requires 95% agreement in both renders; it never waits out a wrong order.

## Verification limits

The local version comparison establishes differences between Demo 7.0.1, release 1.0.2 and 1.1.0;
it does not identify an exact 1.0.1 ship date. Live challenge-menu reads were English on both clients;
Chinese strings and named-language selection passed the code tests but were not read from the live
menu in this batch. No naturally generated fog roll was observed; rule-pool tests and the layer
probes establish eligibility without forcing an event. The live medical probe measured one saw
stroke and the registered injection callback, not a completed assisted/self amputation or a real
antivenom item-use animation. Existing result/receipt and patch tests cover the shared surgery
calculation, but not those full procedures end to end.

The probe called the native tooltip lookup with label hits and the warning method directly; it did
not move a physical pointer or induce a hallucination. Warnings included example content, disconnects,
stale epochs and item projections during entry. Layer 5 also logged a bounded wait for two block
reports and a replay against the already removed spike. Neither client recreated it.
