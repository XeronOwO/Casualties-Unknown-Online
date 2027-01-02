# Layer advance: ending a layer and entering the next one

Reaching the end of a layer, and the choice to go down.

## What the player does

Players reach the floor in any order. Once enough living players are there, the host can choose **Continue** for
the whole party or **Save and exit**. Guests keep playing without a panel. Either side can also use a drill pod
or cargo pod when the team meets that pod's conditions.

## What the game itself does

In 1.0.2, `reversing/release-1.0.2/Assembly-CSharp/WorldGeneration.cs:1138-1171` opens `savePanel` when the
living local body crosses below `-halfHeight + 3.1f` on an ordinary layer. Moving back to or above the line
closes the panel. `ContinueRun` checks `!this.doingRegen && !this.generatingWorld && this.worldExists` and the
local height, clears `forceWalk`, closes the panel, records the deepest layer and starts `RegenerateWorld(false)`
(`WorldGeneration.cs:1395-1404`).

## Rules and states

- **Only the host sees the two choices in co-op.** `Runtime/Session/World/LayerPanelChoicePolicy.cs` hides both
  buttons for guests. `GameAdapter/World/LayerPanelGate.cs` uses `CanOfferLayerChoices` both to show the panel
  and to recheck Continue at the click. The host can choose even while above the line or dead. A guest cannot
  activate Continue through the hidden panel. `GameAdapter/Patches/WorldGenerationContinueRunPatch.cs` replaces
  only the height comparison, preserving the native world checks. Solo play keeps the local height check.
  The tutorial, Heart, surface and lab follow their own progression.
- **The host counts the players currently in the world.** `Runtime/Session/World/LayerPanelVisibility.cs` reads
  `session.InWorldRemoteSteamIds()` and takes each guest's life and position from the same player update.
  Before the first update, a vitals report can establish life or death. A living guest without a position counts
  as waiting, even if the spawn point is below the line. A guest whose life is unknown counts only in the
  denominator. Confirmed deaths and departures leave the count.
- **The required share is a host rule.** `Arrivals.Meets` requires at least one known living player and checks
  `AtFloor / (Living + Unknown)` against `LayerCompleteLivingShare`. With two players and one at the floor,
  50% is enough even while the other player's status is pending. At the default 100% (`1f` in
  `Runtime/Configuration/HostRulesOptions.cs`), the host waits for that player's arrival, confirmed death or
  departure. At 0%, one known living player anywhere suffices.
- **Arriving at the floor affects each player separately.** In 1.0.2, `WorldGeneration.cs:1138-1171` uses
  `!this.savePanel.activeSelf` to detect arrival, sets `forceWalk` only when `allowlayerendmovement` is off and
  checks `LIGHTFOOTED`. Forced walking reduces movement and prevents jumping (`Body.cs:97,131,2363`).
  `GameAdapter/Patches/WorldGenerationPanelVisibilityPatch.cs` uses `LocalArrival` so those checks
  run once per crossing, even for a guest or a host arriving after the panel opened. Crossing back up rearms
  the trigger and leaves `forceWalk` unchanged. On descent, native Continue and the guest's `BeginLocalDescent`
  clear it. Death, a new body, a new world or layer, generation and session teardown discard the arrival flag.
- **Only pod requests can start a descent from a guest.** `GameAdapter/World/LayerAdvanceCoordinator.cs`
  rejects `request.DrillPod is null && request.CargoPod is null` before touching the world. For a pod,
  `LayerAdvancePolicy.DecideDrive` checks that the host has a live world ready to regenerate, then the host
  checks the targeted pod and its team rule. The host's console and story transitions use separate entries.
- **Generation's random stream is ISOLATED, because the game's one stream is shared with everything else.**
  `GameAdapter/WorldGen/WorldGenRandomIsolation.cs`: the game "consumes UnityEngine.Random — one global stream — from many places
  at once: generation coroutines, `Body.Update` sound/particle effects … earthquake timers", and generation "is a cross-frame
  coroutine … that yields every ~100 columns, so without isolation the stream diverges between peers at every suspension point:
  host and guest start from the same captured `Random.state` … but the stream they continue from is polluted by
  frame-rate-dependent consumers in between".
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
  a refused member's native 5 s latch is reset so the next press can try again. The panel's configurable share
  applies only to the panel. Acceptance (2026-11-15): `PodTeamWaitCase` read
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
- **Map conditions belong to a visit, implants belong to players.** Remove the old free-standing
  Blue Heart, its light and its influence on music when replacing the map. Pressure can build below
  the surface at internal depth 8 and throughout depth 9. Leaving for a shallower layer or moving
  beyond 9 clears exposure without healing the injuries it has caused. Rebuilding a body, observing
  it in the world and opening its chart all use the same owner's implant state. None of those
  operations performs the implantation again.
- **Map coordinates use the destination depth.** A skip, double descent or return advances the visit
  number once, regardless of distance. Compare the native map with the run's physical biome depth
  before editing blocks, placing structures or performing world actions. The on-screen depth adds one
  to that value. Keep the visit number for deciding which messages belong to this map.
- **Each participant gets a dose at the laboratory surgery station.** Count the native local
  anaesthetic injector first, include players still entering the shared layer, and leave ordinary
  saline alone. As with the guaranteed chips, the host publishes individual frozen copies in one
  stack. Only the next pickup can draw or receive a click. Once picked up, each is an ordinary item.
  Restoration and reconnection use the remaining items without replenishing the site. If the last
  dose has been taken, the escape sequence can still proceed without highlighting an object.
- **A player's current speech may precede their arrival.** Keep only the newest line for that
  speaker in this visit. Show it on the visible body at its elapsed typing time. Discard it on
  departure, replacement of the map or expiry. The native display budget is one second per
  18 characters plus a three-second hold. A missing body never needs a substitute name label.
- **A layer-relative request carries the generation it was made in.** `LayerAdvanceRequestMsg` "carries the requester's
  kernel generation stamp, the same (run epoch, layer index) identity every layer-relative world report carries, so the host
  arbitrates it against the identity it stamps its own". This refuses a request from a layer the host has already left.
- **A layer's size is the game's own world-unit scale, and the corpus states it so labels cannot disagree.**
  `Runtime/World/WorldUnits.cs`: the game reports DEPTH "by multiplying world units by `0.3f`" (`WorldGeneration.cs`:
  `return -(this.body.transform.position.y - this.halfHeight) * 0.3f`) and converts back where it accumulates
  (`this.totalTraveled / 0.3f`), so "one world unit is 30 cm, and a layer is 2 × halfHeight units — with `halfHeight` of 512
  that is 1024 units, i.e. the 307 m a player reads as 'one layer is ab[out] …'".
- **The layer's timer is the run setting `timelimit` in minutes, and it is what starts the radiation line.**
  `WorldGeneration.cs:258` sets `maxTimePerLayer = GetRunSettingFloat("timelimit") * 60f`, and `:861-863` activates the line when
  "`layerTimeSpent > maxTimePerLayer && !RadiationLine.line.active`" — so a party that lingers is pushed down by the game's own
  deadline, not by a CUO rule.
- **Save and exit has its own path.** Native `SaveAndExit()` (`WorldGeneration.cs:1407-1416`) calls
  `IncreaseDepthByLayer()`, `SaveSystem.SaveGame()` and `PlayerCamera.main.ToMainMenu()`.
  `GameAdapter/Patches/WorldGenerationSaveAndExitPatch.cs` routes the host's action through
  `TakeWorldCutInsteadOfTheNativeSave()` to [save the CUO world and leave](../cross-cutting/saves-and-recovery.md).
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
| the world or group is not ready | The host panel stays closed. If eligibility changes before the host clicks Continue, the party stays on this layer. |
| a guest is at the floor | The guest sees no panel or refusal message. |
| a guest request names neither pod | The host replies `only the host can continue from the floor panel.` in the requester's log. |
| a pod attempt names an earlier layer | The host replies `the host and rider are not on the same layer.` in the requester's log. |

## Who judges

Each client handles its own floor crossing and movement. The host counts arrivals, controls the ordinary panel,
and judges pod requests. Guests start the shared descent when the host announces it.

On the surface layer, the host commits the stable identities of living in-world players who qualify for the scarf
route. Each client then plays its own Merc or Surface Breach story. A player's normal-route descent waits at the
shared story barrier until every route finishes, after which the host moves the party into the lab once. Merc-route
players follow as observers. See the [individual ending ticket](../../backlog/done/individual-mercenary-ending.md)
and the [earlier shared-ending fix](../../backlog/done/1.0-the-guest-can-start-the-wrong-ending.md).

## What travels

The host uses existing player reports to count arrivals. The panel and each client's arrival flag stay local.
The host sends `LayerDescent` on Continue. Clients generate from the host's baseline and keep their carried items.
`RunEndingDecided` carries both the aggregate ending and the sorted Merc-route Steam-ID set on the current layer.
`LayerDescent` carries the later shared move into the lab.

For an ordinary pod, `LayerAdvanceRequest` carries the triggering pod's position and a two-layer step. The host resolves a unique
match on its current layer (within 0.5 world units for placement rounding), then uses its own pod's center. A missing or ambiguous
match refuses the request. The rider's native crouch timing is not re-simulated on the host. The cargo pod has a separate target
field and requests a single-layer advance. A pod request carries an attempt number: a refusal resets only that attempt, with an
8 s retry bound if no decision arrives. The shared descent edge names the winning attempt only to its rider; a different rider's
pending press cannot grant the native pod arrival effects. A member's repair intent carries its generation, exact
pod address and selected kit instance. The result is only the host's committed world-state and item batch.

## What the player sees and hears

Each client plays the game's own transition into the same layer. A committed repair plays the native repair
sound and changes the pod description on both clients. Rejoining or continuing applies the already-fixed state
silently.

## Records

The [resolved panel ticket](../../backlog/resolved/layer-complete-choice-for-members.md) records the 2026-10-24
ruling that "only the HOST presses the end-of-layer choice and a member's buttons are hidden".
[Decision 242](../../decisions/active.md) covers host choice. Decision 174 covers the layer boundary
and the [world-state ticket](../../backlog/done/entity-destruction-drop-guest-fresh-state-loss.md) records its application.

## Gaps

- The exact set of facts classified at the boundary (which are captured, which are resolved before the move, which are
  dropped) is stated by the transient policy; it belongs on this page once read from there.
