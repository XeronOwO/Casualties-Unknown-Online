# Saves and recovery: putting a run back

What a save holds, how it is taken, and what a restore may and may not do.

## What the player does

Cuts a save mid-run, continues it later with the same party, and expects the world, the items and every player's body to
come back where they were when the cut was taken.

## World list repair

The selected root's folders determine the list. A writable listing compares the ordered rows with
`index.json` and repairs missing, duplicate, outdated or invalid rows from that single scan. A missing
cache is expected on first use. One warning counts cached entries with absent folders and directs
the operator to check the save root. A valid last-opened pointer survives a refresh. A read-only
listing creates no directory and never rewrites the cache. Neither path edits worlds or backups.

## What a save holds

- The kernel checkpoint: every domain's authoritative state at the cut.
- The run baseline: what the run was generated from.
- Each present member's character data, keyed by the identity that player presents with.
- The host's current Steam session-cheat grants in `cheat-permissions.json`. The list of automatic grants stays
  outside the world archive and is stored in the host configuration area. It uses Steam account IDs on Steam and
  stable peer IDs derived from authenticated signing keys on IP direct.
- The world diff: what changed in the world since the baseline.
- The in-flight classes: each class of transient state with its declared verdict — captured, resolved before the save, or
  dropped.

## Rules

- The save is a repository of worlds, not a list of slots: one archive per world, keyed by an immutable identity; the
  display name may change without touching the archive.
- CUO's save is independent of the game's own save file: it never reads or writes it.
- A cut is armed by the event that asks for it and taken by the host's pump at one seam.
- Starting a new run or successfully continuing a saved world clears the previous run's pending cut and its deferral.
  A refused Continue preserves the pending cut. `WorldSaveCutSeamTests` exercises both outcomes through the archive writer.
- An in-layer cut records the host's enemy roster with placement data. Continue reuses generated bodies where possible,
  recreates saved runtime spawns, and writes their saved health before the first roster reaches guests. Native movement
  and AI timers restart from the reconstructed bodies. A complete roster
  also suppresses regenerated copies of defeated enemies. Older archives without placement data regenerate native enemies
  and retain terminal IDs. See `EnemyRosterSaveTests` and the `save-continue-reentry` live case.
- **The world owner cuts before leaving; a guest leaves without a cut.** `GameAdapter/Run/SaveCutSeam.cs`: "An authoritative
  leave is also a mid-run cut. It waits at the frame-end cut seam for the transient policy". `GameAdapterBridge.TryDeferMenuReturn`
  keeps runtime-created bodies live until the original load proceeds. A guest leaves before the world tick; if the transport role
  is already cleared, the old guest scene still cannot be pumped as solo. World processing resumes after Unity replaces that scene.
- **The scene-load interception and the pump must agree.** `Runtime/Session/RunMenuReturnPolicy.cs` provides "pure host/guest/solo
  decisions for the deliberate menu return". The pump must replay a suppressed native load while that world remains leavable.
- **A checkpoint travels as chunks, and its schema has its own version.**
  `src/CasualtiesUnknownOnline.Protocol/Versioning/ProtocolConstants.cs` keeps the envelope layout and the checkpoint schema as
  separate numbers (`EnvelopeVersion` and `CheckpointSchemaVersion`) and bounds a checkpoint's transport:
  `CheckpointChunkItemCount = 256` items per chunk and a maximum number of chunks per restore — so a large world is carried in
  a deterministic number of pieces rather than one frame.
- **The native "Save and exit" writes `SaveSystem.SaveGame()`; CUO's does not.** `WorldGeneration.SaveAndExit()`
  (`WorldGeneration.cs:1024-1033`) sets `forceWalk = false`, raises `deepestlayer`, calls `IncreaseDepthByLayer()`, writes the
  game's own save and returns to the menu. CUO keeps the player-facing action and substitutes its own cut, which is the same
  independence decision 165 states — and the reason the acceptance reading for that panel says the save half "leaves `save.sv`
  untouched".
- **The native menu action does not save.** In retail 1.0.2, `PlayerCamera.ToMainMenu()` (`PlayerCamera.cs:685-689`)
  calls `GlobalDark.main.SetSpeedMultiplier(1f)` and `SceneManager.LoadScene("PreGen")`. The pump replays that same action
  after CUO has handled the leave request.
- **The end-of-layer panel's "Save and exit" takes a CUO cut, not the native save.** The accepted reading is that "the save
  half takes a CUO cut and leaves `save.sv` untouched", which is the same independence the save rules state from the other
  direction. The panel itself follows the living share of the party: it appears for a dead host and is gone for a member.
- **In-flight state gets one explicit verdict per class, and a cut may WAIT for it.**
  `Runtime/Session/Persistence/WorldTransientPolicy.cs` splits the classes three ways: `ResolveBeforeSave` for state that
  exists only because an operation spans frames ("a break's drops do not exist yet in the frame the block broke, a drop's throw
  velocity lands a frame later") — "capturing them is impossible … and dropping them would lose the items, so the cut WAITS —
  the armed request stays armed and the frame-end seam retries, bounded by `WorldCutDeferral.MaxFrames`"; `DropWithLog` for
  state whose effect is already in the kernel or that the restored world re-derives ("the run clock, the earthquake timers,
  item velocity — the kernel owns positions only"), where capturing would be "a second source of truth", so a cut NAMES them
  and goes on; and `Capture` for the world facts a cut carries as data ("the decided native values and the radiation line ride
  `world-transients.json`").
- **Restore native facts at world entry.** When the live world is ready,
  `RestoredWorldFactReplay.ApplyIfPending` writes the pending archive to
  that generation and reports which rows could not be applied. Geyser
  restoration uses the same world-entry event as the other layer facts. The
  shared trap layout includes geysers in inactive chunks, so its authoritative
  removal pass uses the same visible and inactive set as the liquid-type table.
  A guest holds checkpoint trap facts until the matching layer is ready. A
  spent explosive trap restores its terminal state. Blast effects and local
  injury are applied when the live event is relayed.
  Game 1.0.2 calls `BuildingEntity.CheckDamage` from the health setter.
  That hook retires a runtime creation's key at death and lets the
  designated client roll its drops. The host therefore omits the spent
  mine from a late joiner's runtime-entity snapshot.
- **A spent medical station is not a new treatment.** Continue and late join
  restore `didHeal = true` and the grey, non-interactive building. Only a
  first live trigger plays `medicalstation` and can start the three-second
  laser and heal, even if the joining player is standing inside the station.
  On build `27388784` the entering body's owner reports the exact mount. The host
  commits one recipient. Only that client starts `MedStationScript.HealBody`.
  Observers track the recipient with the beam. The host halves the guest's
  authoritative bleeding at beam completion in the same world and session.
  `GameAdapter/World/FirstContactSync.cs` restores only the spent latch
  under [decision 175](../../decisions/active.md) ("the entity's own latch or value").
- **A player's name is not proof of ownership.** `WorldCharacterBinder` matches the full direct
  public-key fingerprint or the verified Steam account. Membership, not the "in world" flag,
  determines presence. Duplicate names do not affect save, continue, late entry or reconnect.
  Body and inventory use the same decision. Reject ambiguous matches; keep an unmatched file
  for the absent player. Archive schema 2 rejects old name-based saves without rewriting them.
- A saved character keeps the native achievement restriction independently of command permissions.
  Only restoring one's own character can set this process flag. A clean save never clears it.
  The game disables awards until restart (`SaveSystem.cs:503–507`). Viewing a teammate has no effect.
- **Cheat authorization has two independent layers.** Steam session grants are written with the current world cut and
  restored on Continue. IP-direct grants are scoped to that direct session and are not captured as archive grants. A
  separate host-local list grants cheats to verified members on admission, on new runs and on Continue. Apply it
  even when the member joined the lobby before loading the world. It is keyed by the
  Steam account ID on Steam or by the stable peer ID derived from the authenticated signing key on IP direct. Revoking
  a current grant leaves automatic grants unchanged. Turning off automatic grants preserves the current grant.
  Over direct IP, only report discarded archive grants when the archive actually contained them. A saved character does not carry either layer.
  A cut has a single grant roster, which may be empty. A malformed roster or duplicate rows leave all archived
  grants unset and produce a damage report. Continue can still restore the world and its characters.
- **Switching transports requires proof on both sides of the link.** The host records a direct
  fingerprint against the actual Steam sender only after verifying a signature covering the
  lobby, host and sender. The host links its own account locally. The same Steam account can
  retrieve a character on another device. A new direct key must first be linked on that host
  through Steam. Only the most recently linked key represents the account in direct play.
  A different Steam account cannot take over an existing link. This local mapping grants
  neither admission nor operator permissions.
- **A connection replacement is one player.** On confirmed IP adoption the host projects the previous connection's
  terminal facts over the snapshot before registering the replacement. The inventory move and the removal of the
  previous registration commit together, including for an empty inventory. A carry link to the departed body ends;
  skills and paid treatment follow the player. Checkpoint replay after the move uses the replacement's facts. The
  same rule applies when opening IP hosting changes the solo player's ID. A disconnect alone removes no saved player.
- **A continue restores the run's OWN world, not a stale one.** The recorded defect was "A Continue after a run opens a stale
  world (the layer-mod baseline then diverges)"; the fix moves the pointer to the run's own world at the first committed cut,
  and the acceptance reading is that all three clients "generated from the same decision entry state … and applied the same
  modifier (index 5) with zero `[LayerMod] baseline divergence`".
- A restore is repair mode with minimal loss, per entry: an entry whose content no longer exists is skipped with a
  recorded reason, and one broken entry never fails the whole cut.
- A member's stored character is applied by the client that can apply it; on a continue, the keys present peers claim are
  bound to those peers. Unclaimed characters from the restored archive remain available to admitted guests. This includes
  guests joining a room opened after a solo Continue. The host resolves the guest's transport key when it prepares the
  hand-over. When the transport changes, a unique match for the archived client identity
  digest links the two keys even when the display names differ. A matching installation
  still needs its original config identity. Older records without a digest can match
  through the legacy unambiguous display-name rule.
- **The inventory follows the character claim.** Before kernel restore, `WorldCharacterClaimPlan.BindInventory`
  walks each saved inventory tree and binds its `Carried` and `Contained` rows by item instance ID to the
  present claimant. Parent IDs, revisions and item data survive. Replacing an old actor ID everywhere could
  move unrelated items when a peer ID is reused. Rows without a unique present claimant stay out of the live
  checkpoint. A character's `ownerPeerId` links a resolved claim to that cut's player row, carry links
  and installed limb items. It cannot grant a claim. A pending character keeps its body and installed
  items outside the live tables until admitted, with the original item IDs reserved. Opening a room
  over a solo run rekeys the local inventory tree and installed items in one host batch before the first
  handshake. The same atomic transfer applies to a returning member with a new connection ID. The
  [Steam round trip](../../backlog/done/1.0-transport-handover-identity.md#steam-and-ip-on-build-27388784)
  checks both players through two successive saves.
- **A member pulled back into a restored world receives its character BEFORE the entry instruction.** The continue binds the
  archive's characters to the present peers (`WorldRestoreApplier.cs:342-343`), and the entry instruction is what starts a
  following member's regeneration; that member's fresh body reports the starting supplies within a second, and the report
  replaces the bound row (`SaveReportedCharacterData` -> `SaveCharacterData`). The invitation carries both: the start-gate
  pump hands each still-outside member its stored character once per run entry and sends that tick's `WorldJoin` right after
  it, and a mid-generation handshake's entry group does the same. The receiver keeps a peer hand-over across the follow and
  drops it only when this client starts its own run (`LocalCharacterRestoreQueue`), so a follower's
  `RunSaveCoordinator.BeginRun` cancels its own-run restore only. The 2026-11-17 readings: the following member's fresh body
  carried the four starting supplies and the later reconnect adoption handed them back, and the first hand-over attempt sent
  nothing because the host was not yet in its own world when the invitation went out; [the
  ticket](../../backlog/done/1.0-followed-continue-keeps-no-character.md) owns the fix.
- **A consumed one-shot trap the restored layer does not have is satisfied, not refused.** A mine, turret or unstable
  crystal absent at its recorded cell cannot be armed, so the absence IS the consumed state: the restore applies the row and
  replays the explosion as presentation only. A state row is different — it needs the entity, and a missing one stays a
  refusal. The 2026-11-17 reading: a mine staged after the world was generated never returns in the regenerated layer, and
  refusing its consumption row reported `restore INCOMPLETE` for a world that was correct (1 refused row — that mine's own
  consumption — while the two destroyed-building rows applied). [The
  ticket](../../backlog/done/1.0-save-after-building-damage-loses-entity.md) owns the fix.
- The native shuttle door retires its animation controller after ten seconds
  (`ShuttleStartOpen.cs:14-41`). When a saved opening is older than that and the scene
  has no controller, its animation has ended. A missing live target, a younger
  snapshot, or a controller elsewhere or inactive still requires investigation.
- **A cut names only the buildings the live world still has.** The kernel's health fact for a building is the value the
  blast reported when it landed, and the game can fell that building afterwards through its own support loss, which reports
  nothing — so the kernel keeps a positive health for an entity that no longer stands. The cut therefore reads the live world
  at the cut instant (`CutBuildingHealthReconcile`, through `INativeWorldFacts.LiveBuildingHealthAt`, the same point lookup
  the restore applies a health row with): a building that is gone is recorded destroyed, and a health the world has moved on
  from is written as the live value. A cut taken with no live world cannot answer, and keeps the kernel's facts untouched —
  which is why "can the world answer" is a separate question from the answer itself. The 2026-11-17 reading: the cut named
  health 1437.9 at cell (5,492) whose building the blast had already felled; the continue refused that row and reported the
  world incomplete. [The ticket](../../backlog/done/1.0-save-after-building-damage-loses-entity.md) owns the fix.
- **A health row for a building the regenerated layer does not have is recorded destroyed when its neighbourhood does.** The
  fell can land after the cut, so the archive holds a positive health for a building the next continue's layer does not
  contain — the block state the layer derives it from is the same state that removed its support. The restore therefore asks
  two questions: does a building stand at the row (3 m, inactive chunks included)? If not, does the layer have that AREA at
  all (another building within 25 m)? An area that exists without the row's building means the fell is the truth and the row
  is applied as destroyed; an area that does not exist means the layer has not produced it yet, and the row stays refused, so
  a real loss is still a red. The 2026-11-18 measurement: one refusal in five fresh focused runs, the nearest other building
  9.3 m away. [The ticket](../../backlog/done/1.0-cut-outlives-a-felled-building.md) owns the reading.
- **Restoring a ground item does not give it a physics step.** On the host or in solo play, both reused and new
  objects wait for the first native check at their restored position. `Item.cs:147-156` (build 27388784) sets
  `rb.simulated` from chunk visibility and time scale. `LiquidAffect.cs:29-35` skips unsimulated items. Otherwise
  a dormant item can fall into lava before the first check. Active players still wake nearby items as usual.
- **The temporary starting kit is not a death drop.** The restore empties the slots before writing the saved body's
  consciousness. `InventorySlot.cs:46-52` (build 27388784) calls `DropItem` on an unconscious body, and
  `Body.cs:1412-1415` checks the slot's child count. Deferred destruction alone would let the temporary hand item
  leave the slot as a new item. The second pass restores the actual kit from the character record.
- **Only the owner drops items on collapse.** A remote body can inherit the viewer's hand items before the
  first character snapshot. `RemoteBodyFactory` clears `dropWhenUnconscious` on the clone's slots only.
  Native `InventorySlot.Start` still sets the indices, but `Update` cannot drop a copied item or a display
  proxy when the remote body is unconscious. The owner's real drop travels through the usual item report.
- **A refused restore child falls to the ground, not into nothing.** The accepted record is that the refused child is dropped into the world and reported, read across all three rows — the identity is kept because the item exists in the world rather than being destroyed.
- **An in-flight restore account releases its arms.** A restore that finishes its account must release the entity and native arms it held rather than leaking them: the family's record ran its four named classes 66/66 with every row re-read as passed.
- **Continue restores stock trap placements before their per-object state.**
  Mid-run cuts carry `generated-geysers` and `generated-spikes` layouts with root
  positions and support cells. The spike layout also keeps rotation and the native spent
  flag. Continue reconciles the stock roots before applying world-entity facts. After a
  successful layout restore only surviving spent seats receive the corresponding spike
  history. A removed spike can leave a trigger record and drops after losing its support.
  An empty layout removes the regenerated stock roots of its kind. A cut without the
  layout uses the regenerated positions. Runtime-spawned entities keep their own replay path.
- **A saved geyser type survives the object's own start.** `GeyserStateTable.Capture`
  includes started geysers and already restored types awaiting activation. `Apply`
  pairs one saved row with one live geyser, shortest distance first within six metres.
  It reports unmatched rows with their nearest live objects. The native start
  hook reapplies a remembered type after initialization.
- A refused restore child keeps its identity where the design says it goes (the ground), rather than being dropped
  silently.
- **A cut records a KIND and a REASON, and only the kind is policy.** `src/CasualtiesUnknownOnline.Runtime/Persistence/WorldCutKind.cs`
  names the three kinds (the layer boundary, an arbitrary moment inside a layer, the interval autosave) and
  `WorldCutReason.cs` says what the reason is for: "the reason is provenance, not policy: several reasons can produce the
  same kind of cut, and the restore path treats them identically".
- **The folder is the unit of the writer lease, not the process.** `WorldLease.cs` implements decision 164's single-writer
  rule per FOLDER, because two instances pointed at one world "would otherwise interleave the [transaction]": both would
  stage into the one `.staging/` and "both would rename `live/` aside, so the loser's snapshot is deleted by a commit it never
  saw. Nothing in the archive would say what happened; the player would simply find an older world".
- **A fallback promotes the good archive and keeps the refused one as evidence.** `WorldBackupPromotion.cs`: a restore that
  falls back "used to leave the world folder exactly as it was: the good archive was read in memory, and the refused snapshot
  stayed in `live/` until the next cut's transaction renamed it to `.previous/` and deleted it. The evidence of what went wrong
  was destroyed by the very next autosave." Now the good archive becomes live and the refused one is kept where nothing writes.
- **A load says which of three states it came from.** `WorldLoadState` is `Current` (the live snapshot read and passed the
  manifest gate), `RecoveredLive` ("the live snapshot read, but a crash leftover was repaired on the way in") or
  `BackupFallback` ("the live snapshot was unusable; a backup archive was opened instead"), and `ChecksumPolicy` is what makes
  the gate real: `Required` reports a mismatched digest as damaged, `None` records digests without enforcing them.
- **An absent native field is NAMED, never defaulted.** `GameAdapter/Character/CharacterDataCapture.cs`: a capture with no
  live scene port "captures a snapshot without them, which is exactly the state the restore path NAMES rather than defaults" —
  so a character restored from an archive that never held the native fields reports the absence instead of inventing values.

## Values the archive must carry

The archive carries the layer timer and run clock base. A mid-run joiner receives the same clock base.

`StartingSupplyCoordinator` decides once per body after the entry group identifies the character.
In 1.0.2 `WorldPlacePlayer` supplies the ordinary depth-zero layer. CUO supplies a new character who
joins on a later layer using the run setting and native slots. A saved character keeps its entire
inventory, including empty slots. Emptying a bag or replacing the world object cannot trigger a grant.

The player facts a cut carries are the DURABLE ones and only those: `src/CasualtiesUnknownOnline.GameState/Domains/Players/PlayerState.cs` holds alive/conscious, the carry relation, the limb and body latches, and the skills, while "high-frequency movement fields remain a stream" — and `PlayerSkillsState.cs` says why skills belong there: "they change through permanent progression or run rules (respawn keep/reset), so they belong to the player domain and ride checkpoint/wire/save like the other durable player facts".

## What travels

The checkpoint's typed state, the run baseline, each present member's character data, the world diff and the in-flight classes' verdicts; a restore delivers the same back to the clients that own each part.

## Refusals and recovery

| Condition | What happens |
|---|---|
| an entry's content no longer exists | the entry is skipped and the skip is reported |
| a stored key has no present owner | the entry waits for its owner |
| the archive's world identity no longer matches | the archive is not applied to the wrong world |
| a restore throws mid-way | the archive is left intact for a second attempt |

## Who judges

The host takes and holds the cut; a restore is applied by the host and delivered to the clients that own each part.

## What the player sees and hears

A cut produces no player-visible interruption; a continue puts each player back on their own body in the same world.

## Records

Decisions 162–170 (the save family), and the acceptance records of the continue/layer work in `../../backlog/`.

On game `26666273`, `milestone-recheck-01` on Release `30db1de64` wrote and bound three characters, but the old live handover selected the other same-named member and kicked it as a stale connection. The failure occurred after successful archive binding. `CharacterSnapshotArchive.AdoptPreviousPresence` had supplied only the display name to the reconnect selection, even when the two handshakes carried different client identities.

On Release `0.1.0+f633fdfd7dc2f0b96adf59b0339289604d56049f`, `identity-live-01` passed all four targeted cases (`two-member-continue`, `save-write-interrupted`, `save-continue-reentry`, `cargo-pod`). In the same-name three-client case all three characters bound; each body kept its own swatch (3, 5, 7), and the host saw two five-item member inventories with no orphaned items. The interrupted-write case restored swatch 7 on the same bandage from the latest completed backup; its two host errors were the expected bad-live-archive and fallback reports. The four cases took 261.0 s, or 279.3 s through cleanup. This is IP-direct evidence, not a new Steam milestone.

`milestone-crash-04` on the same Release package also passed `host-crash-restart`: after forcibly ending only the acceptance host, the new host read the live archive at revision 402 and the member rejoined over IP. The inventory retained eight saved rows, including exactly one member lantern with instance `8612673022` and swatch 5. The case took 63.1 s, or 102.3 s through cleanup. The acceptance harness invokes its built launcher directly for relaunch; the nested CLI had failed before it could start the replacement client.

## Gaps

- The exact list of in-flight classes and their verdicts is declared by the transient policy; it belongs on this page
  once read from there.
- What a player sees when their own stored character cannot be applied is not recorded here yet.
