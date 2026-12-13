# Layer advance: ending a layer and entering the next one

Reaching the end of a layer, and the choice to go down.

## What the player does

Reaches the bottom of a layer, where the game offers the way down, and chooses it. The player expects the whole party to
move together: whoever chooses the descent does not leave the others behind, and no fact from the layer being left
survives into the layer being entered.

## What the game itself does

The descent is the game's own layer transition: the world generates the next layer and the bodies are placed in it. In
co-op the choice must be one member's choice applied to a host-owned world.

## Rules and states

- The choice is the MEMBER's; the layer is the HOST's. A member who chooses the descent reports the intent; the host
  decides when the party moves, so two members choosing at once cannot generate two worlds.
- **Generation's random stream is ISOLATED, because the game's one stream is shared with everything else.**
  `GameAdapter/WorldGen/WorldGenRandomIsolation.cs`: the game "consumes UnityEngine.Random — one global stream — from many places
  at once: generation coroutines, `Body.Update` sound/particle effects … earthquake timers", and generation "is a cross-frame
  coroutine … that yields every ~100 columns, so without isolation the stream diverges between peers at every suspension point:
  host and guest start from the same captured `Random.state` … but the stream they continue from is polluted by
  frame-rate-dependent consumers in between".
- **The advance guard is the game's own, minus the clause that ties it to the local body.** `LayerAdvancePolicy.DecideDrive`
  is "the native entry's own guard (`WorldGeneration.ContinueRun`, `WorldGeneration.cs:1013`) minus its LOCAL-BODY clause":
  `!doingRegen && !generatingWorld && worldExists` are the clauses that ask "can this world take a regeneration right now?",
  "and the fourth — the local body standing at the layer's bottom — is the clause that ties the choice to the body that made
  it", which a member's admitted request must not be held to.
- **The host's panel and Continue action use the same living-share rule.** On ordinary layers, `LayerPanelGate`
  counts every living body in the world and how many are below `-halfHeight + 3.1`. The required share can be met
  while the host is elsewhere or dead. One late-frame pass shows the host panel or keeps the guest panel closed.
  The host's Continue button rechecks the share and invokes native progression, which still checks that the world is ready.
  Solo play uses the game's local-height rule. The Heart, surface and lab own their own transitions.
- **Arriving at the floor is local, even when the panel is already open or never appears.** In 1.0.2,
  `reversing/release-1.0.2/Assembly-CSharp/WorldGeneration.cs:1138-1171` uses `!this.savePanel.activeSelf` to detect
  arrival, sets `forceWalk` only when `allowlayerendmovement` is off and checks `LIGHTFOOTED`. On ordinary co-op layers,
  `GameAdapter/Patches/WorldGenerationPanelVisibilityPatch.cs` gives these native checks a separate `LocalArrival`
  state. A host arriving after the group threshold still takes the same movement rule; a guest staying below the line
  does not replay arrival every frame. The native upward crossing rearms the trigger. Death, a new local body, a new
  world or layer, generation and session teardown discard it. This state never travels and never grants a choice.
- **Either player can repair the ordinary drill pod for the team.** Native `DrillPod.OnUse` selects a carried
  `drillrepairkit` through `Body.FindByIdThorough`. In co-op the host commits that kit's consumption and that exact
  pod's working state together. A second use does not spend another kit. The same-layer save keeps the repair of a
  generated pod; the next layer does not inherit it. Cargo pods use a different action and do not take a repair kit.
- **The drill pod's trigger belongs to the living team, not to the nearest press.**
  `DrillPod.cs:18-33` fires after ONE body holds crouch under the pod for 5 s (inside `|x - pod.x| < 1.5` and
  `|y - pod.y| < 5`). In co-op that press starts a two-layer descent for the whole session, so the host applies
  `Runtime/Session/World/PodTeamGate.cs`: every living, connected member must be inside the same 1.5 × 5 area before
  the descent may start. Dead and disconnected members are not counted; a living member whose body the host cannot
  place yet counts as missing (a body that has not loaded is never treated as a body that is away), and the host's
  refusal names the missing members. The gate is enforced both for a host's own pod press and for a member's request;
  a refused member's native 5 s latch is reset so the next press can try again. The end-of-layer panel keeps its own
  all-living rule above; the console's debug descent is untouched. Acceptance (2026-11-15): `PodTeamWaitCase` read
  the host's refusal naming the away member with both layers unchanged, then both clients at the pod and both at
  `biomeDepth=2`; the full suite was 35/35 with zero errors.
- **Each living player completes their own Blue Heart implantation before the cargo pod can leave.** In a non-endless
  run, `BlueHeart.cs:31-36,53-74` starts the player's native animation when their body is standing and within 10 units.
  Its completion implants the cargo and applies the native wounds on that body. Approaching or finishing does not move
  other players. An already implanted body restored on the same layer does not replay the animation or take the wounds again.
- **The cargo drill pod is a separate one-layer trigger.** `CargoDrillPod.cs:36-57` latches local readiness from the
  body's cargo. A living player then uses the pod. The host resolves the same pod in the current world and checks that
  every living in-world player both has cargo and is within the native radial use range (`PlayerCamera.cs:1601`). A peer's
  readiness comes from a current-entry character report stored by the host, not an old saved row; an in-world peer without
  a current body or report is still missing. A confirmed departure or death removes that player from the gate. A refusal
  leaves the pod usable for retry. One accepted use starts one shared descent and each body keeps its own cargo.
- **A layer-relative request carries the generation it was made in.** `LayerAdvanceRequestMsg` "carries the requester's
  kernel generation stamp, the same (run epoch, layer index) identity every layer-relative world report carries, so the host
  arbitrates it against the identity it stamps its own". This refuses a request from a layer the host has already left.
- **A layer's size is the game's own world-unit scale, and the corpus states it so labels cannot disagree.**
  `Runtime/World/WorldUnits.cs`: the game reports DEPTH "by multiplying world units by `0.3f`" (`WorldGeneration.cs`:
  `return -(this.body.transform.position.y - this.halfHeight) * 0.3f`) and converts back where it accumulates
  (`this.totalTraveled / 0.3f`), so "one world unit is 30 cm, and a layer is 2 × halfHeight units — with `halfHeight` of 512
  that is 1024 units, i.e. the 307 m a player reads as 'one layer is ab[out] …'".
- **Both of the panel's choices are the HOST's, and a member does not see them at all.**
  `src/CasualtiesUnknownOnline.Runtime/Session/World/LayerPanelChoicePolicy.cs` implements the user's 2026-10-24 ruling:
  "only the host" may press "Continue" (next layer) or "Save and exit"; on a member both are HIDDEN rather than refused,
  "because a control a player may not use should not be there to press". Solo play and the host keep both.
- **The layer's timer is the run setting `timelimit` in minutes, and it is what starts the radiation line.**
  `WorldGeneration.cs:258` sets `maxTimePerLayer = GetRunSettingFloat("timelimit") * 60f`, and `:861-863` activates the line when
  "`layerTimeSpent > maxTimePerLayer && !RadiationLine.line.active`" — so a party that lingers is pushed down by the game's own
  deadline, not by a CUO rule.
- **The game's own "Save and exit" writes its save; CUO's replacement deliberately does not.** `SaveAndExit()`
  (`WorldGeneration.cs:1024-1033`) sets `forceWalk = false`, raises `deepestlayer`, calls `IncreaseDepthByLayer()`,
  `SaveSystem.SaveGame()` and `PlayerCamera.main.ToMainMenu()`. CUO keeps the player-facing action but takes a CUO cut instead,
  which is the same independence the saves page states from the other direction.
- **Whether the host's panel appears is decided from the LIVING share, not from the host's own body.**
  `LayerPanelVisibility.cs`: "the native panel's own trigger is the LOCAL b[ody]", which "cannot answer the question when the
  host's body is dead or when the host is not the one at…", so the host decides from the group's state — `ShouldShow(living,
  atTheFloor, requiredShare)` is false with nobody alive, true with a share of 0 ("the no-threshold setting"), and otherwise
  shows when `bodiesAtTheFloor / living >= requiredShare`.
- **A refused advance is answered, and the answer can only come from the host.** `LayerAdvanceRefusedHandler` exists because
  "the member suppresse[s its] own descent when it asked, so this line is what tells it the layer did not move", and the
  channel is host-to-guest so "a forged answer cannot print attacker-chosen text on a member's log" — a refusal is a fact
  only the host may state.
- **The layer's own rarity numbers start neutral and may only be scaled by generation.**
  `src/CasualtiesUnknownOnline.GameState/Domains/World/RunRarityMultipliers.cs` fixes `Neutral = 1f` because the game
  "initializes `WorldGeneration.lootRarityMultiplier` / `trapRarityMultiplier` to 1f … and only ever scales them during
  generation — per layer … never inside a running layer", and it REFUSES a non-finite value on every path into the kernel
  (the command path, the applied wire batch and the checkpoint restore) "so the layer keeps the game's own values instead of
  being scaled by a number that has no meaning".
- **A generating side must use the RUN's seed carrier and multipliers, not the game's fresh ones.**
  `src/CasualtiesUnknownOnline.GameState/Domains/World/RunState.cs` says the raw `RandomState` "is the game's only seed
  carrier (the game has no numeric seed)", and that the multipliers belong to the run because generation consumes them: "a
  side that generates the layer with the game's fresh 1.0 instead of the run's current value produces a different world".
- A fact about the layer being LEFT must not survive into the layer being ENTERED: the layer boundary is one family under
  one rule, and every such fact is classified rather than silently kept or silently dropped.
- Items the player carries cross the boundary with them; world facts belong to the layer they were created in.
- **"Rooted in the world" is one shared rule, and it decides what a boundary may drop.**
  `src/CasualtiesUnknownOnline.GameState/Domains/Items/ItemLocationChain.cs` is the single walk behind "is this item inside
  that container", "how deep", "does the chain end in the world" and the cycle check, and it is public because the archive
  asks it too: "two copies of this walk would eventually disagree about what 'in the world' means, and the layer-boundary
  reset and the archive would then drop different subtrees". Its verdicts are explicit — a carried item and its contents are
  NOT world-rooted ("it travels with the player"), an applied item is not rooted either ("an installed splint survives the
  cut exactly as a carried item does"), and a terminal item is not rooted because "its chain has ended, and a terminal record
  is never resurrected".
- A member who is out of the world when the host descends is placed when it arrives.
- **The group enters together.** Members remain in the world scene and generate the new layer from the host's
  baseline. If a member misses the descent edge, the ordinary `WorldJoin` can return it to the group.
- **The new layer supplies the spawn.** A body that survives descent keeps its live character through repeated
  saved-character handbacks. The receiver checks the native body even while generation hides it from scene reports.
  A new body can receive its archived character, and an explicit respawn can apply to the body that followed.

## Refusals

| Condition | The player reads |
|---|---|
| the descent is not offered yet | the game's own condition, no CUO line |
| the layer moved while the request was in flight | the request is abandoned with the layer it belonged to |

## Who judges

The host owns the layer transition; a member's request is an intent, never a prediction of the new world. The member's
own client shows its body moving only when the host's new layer state arrives.

On the surface layer, the host reaches the exit and the game's scarf check chooses Merc or Surface Breach. Every guest
plays that choice once, including a guest who reached the exit early or is still below it. After Surface Breach, the
host's native descent moves the party into the lab. See the [surface ending ticket](../../backlog/done/1.0-the-guest-can-start-the-wrong-ending.md).

## What travels

The intent to descend, the host's decision, and the new layer's state: the generated world, the bodies' placement, and
the items that cross with their owners.
`RunEndingDecided` carries the surface choice on the current layer. `LayerDescent` carries the later move into the lab.
For an ordinary pod, `LayerAdvanceRequest` carries the triggering pod's position and a two-layer step. The host resolves a unique
match on its current layer (within 0.5 world units for placement rounding), then uses its own pod's center. A missing or ambiguous
match refuses the request. The rider's native crouch timing is not re-simulated on the host. The cargo pod has a separate target
field and requests a single-layer advance. A pod request carries an attempt number: a refusal resets only that attempt, with an
8 s retry bound if no decision arrives. The shared descent edge names the winning attempt only to its rider; a different rider's
pending press cannot grant the native pod arrival effects. A member's repair intent carries its generation, exact
pod address and selected kit instance. The result is only the host's committed world-state and item batch.

## What the player sees and hears

The descent plays the game's own transition; the party arrives in the same layer at the same moment, and every client
shows the same new world. A committed repair plays the native repair sound and changes the pod description on both
clients. Rejoining or continuing applies the already-fixed state silently.

## Records

`../../architecture/surfaces.md` (world overlays row is unrelated; the layer boundary is a kernel rule), decisions 174
(the boundary is one family under one rule) and 242 (the choice is the member's, the layer is the host's). Accepted:
`../../backlog/done/entity-destruction-drop-guest-fresh-state-loss.md` (the boundary family's record).

## Gaps

- The exact set of facts classified at the boundary (which are captured, which are resolved before the move, which are
  dropped) is stated by the transient policy; it belongs on this page once read from there.
