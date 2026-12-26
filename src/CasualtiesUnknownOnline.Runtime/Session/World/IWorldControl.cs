using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.GameState.Domains.Fluids;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>World operations and events available to packet handlers.</summary>
public interface IWorldControl : IWorldSocialControl
{
	StoryChannel Story { get; }

	/// <summary>The host's current loading artwork roster, including players without bodies yet.</summary>
	IReadOnlyList<ulong> LoadingParticipants { get; }

	void ReceiveLoadingParty(IReadOnlyList<ulong> participants);

	/// <summary>The guest report-recovery surface (block state, partial damage, break drops): the channels that own their tables, reached directly instead of through forwarding members.</summary>
	IWorldBlockReportControl BlockReports { get; }

	WorldStartParams? WorldParams { get; set; }
	RunDecisionService Decisions { get; }

	/// <summary>Host only: publish the world-start parameters as the generation baseline (captured at the host's click/boundary moment).</summary>
	void PublishWorldParams(WorldStartParams parameters);

	/// <summary>Host or solo: lock the scarf-holding identities and return the aggregate surface route.</summary>
	RunEnding DecideRunEnding(IReadOnlyList<ulong> mercenaryEndingPlayers);

	/// <summary>The current kernel run's committed surface branch.</summary>
	RunEnding CurrentRunEnding { get; }

	/// <summary>Stable identities locked to the personal Merc story for this run.</summary>
	IReadOnlyList<ulong> MercenaryEndingPlayers { get; }

	/// <summary>Host only: publish the run/layer clocks read off the live world (the generation boundary, and the world-entry edge where a member's own clocks have just been applied). Sent with the world-entry and repair groups.</summary>
	void PublishRunFacts(RunClockFacts facts);

	/// <summary>Host: invite members who have yet to enter this run or their assigned descent. The entry also carries whether a new Play-screen run requires a fresh character choice.</summary>
	void SendWorldJoin(bool isTutorial, bool retry = false);
	void SetFreshRunCharacterChoice(bool freshRun);

	/// <summary>Host: send a targeted world-join instruction (a reconnecting member's re-entry).</summary>
	void SendWorldJoinTo(ulong steamId);

	/// <summary>
	/// Host: whether a run baseline is committed in the kernel — the fact <see cref="SendWorldJoinTo"/>
	/// makes its baseline promise from (<c>RunBaselineFollows</c>), and the condition a re-entry answer
	/// is admitted on. With no committed baseline the instruction promises nothing and the member's
	/// generation waits on params that never arrive, so the answer is refused by name instead.
	/// </summary>
	bool HasCommittedRunBaseline { get; }

	/// <summary>
	/// This side's committed world/layer generation — the kernel run baseline every direct world report is
	/// stamped with (run epoch + layer). A character snapshot stamps the same identity when it is captured;
	/// a restore compares it with this value so a position from another layer is not applied. Null = this
	/// side holds no committed run baseline yet (the stamp is then unknown, never another layer).
	/// </summary>
	WorldGenerationMsg? CurrentGeneration { get; }

	/// <summary>
	/// Host only: this host's world is advancing a layer now — tell every handshaken member currently in
	/// it to generate its own new layer from this host's baseline, and record them on the start gate as
	/// expected back so the gate holds until they are all in. <paramref name="twice"/> is the native
	/// two-layer step (the drill pod). Nothing is sent without a committed run baseline: that is the
	/// baseline the members generate from, and an unstamped edge has no layer to accept it for.
	/// </summary>
	void SendLayerDescent(bool twice, ulong podRequester = 0, ulong podAttempt = 0, int? targetLayer = null);

	/// <summary>Guest: the host's descent edge arrived — raised only for the generation this member is in, after the held baseline is dropped so the local generation waits for the host's new one.</summary>
	void FireLayerDescentReceived(LayerDescentMsg msg);

	/// <summary>Guest: start the local generation now and wait for the gate. The pod attempt is nonzero only for the winning rider.</summary>
	event Action<LayerDescentMsg>? LayerDescentReceived;

	/// <summary>Host only: a run started (click moment) but the host is not in the world yet — mid-generation handshakes may follow immediately.</summary>
	bool HostRunPending { get; }

	void SetHostRunPending(bool pending);

	/// <summary>Host: a guest reported block damage at a cell (sender = the reporter; drops ride the break — the host arbitrates; MetalBonus preserves the ×10 metallic multiplier; <paramref name="contribution"/> = this sender's CUMULATIVE own damage on that cell, 0 when it could not account for it). Guest: the host relayed it. <paramref name="generation"/> is the report's world/layer stamp, and the raised event carries the comparison against this side's own generation: a STALE report belongs to another world and must be refused (its drops rolled back) before any world write. The host resolves the contribution against its per-sender ledger and the raised event carries the INCREMENT to apply, so nothing is applied or relayed for damage this host already accounts for.</summary>
	void FireBlockDamagedReceived(ulong sender, int x, int y, float damage, bool metalBonus, IReadOnlyList<BlockDropEntryMsg>? drops, IReadOnlyList<TrapDropEntryMsg>? buildingDrops, float contribution, WorldGenerationMsg? generation);

	event Action<ulong, int, int, float, bool, IReadOnlyList<BlockDropEntryMsg>?, IReadOnlyList<TrapDropEntryMsg>?, WorldGenerationRelation>? BlockDamagedReceived;

	/// <summary>Report a locally-performed block damage (drops = the break's drops, null/empty = damage only; buildingDrops = building-death drops from the same break, null/empty = none): guest → host report, host → broadcast to all synced members. <paramref name="contribution"/> is the sender's cumulative own damage on the cell in the game's accumulated units (0 when the sender cannot account for it or the message is a break/drop payload).</summary>
	void SendBlockDamaged(int x, int y, float damage, bool metalBonus, float contribution, IReadOnlyList<BlockDropEntryMsg>? drops, IReadOnlyList<TrapDropEntryMsg>? buildingDrops);

	/// <summary>Host only: relay damage this host APPLIED to the other members (source excluded). The damage is the increment in the game's accumulated units, and no contribution rides along — a third party accumulates what it is handed, and only the host keeps the per-sender ledger.</summary>
	void BroadcastBlockDamaged(ulong excludeSteamId, int x, int y, float damage, bool metalBonus, IReadOnlyList<BlockDropEntryMsg>? drops, IReadOnlyList<TrapDropEntryMsg>? buildingDrops);

	/// <summary>
	/// Host only: this host's world has ENDED (it performed its own leave) — every handshaken member still
	/// standing in it must leave too. Sent once, after the leave, and never for a member's own exit: a
	/// member's leave removes only its own copy of the world. <paramref name="runId"/> names the run being
	/// ended; zero asks the world service to scope it to the host's current kernel run.
	/// </summary>
	void PublishRunEnded(long runId);

	/// <summary>Drop the kernel run without telling anyone — a new run is starting from the menu.</summary>
	void ResetRunState();

	/// <summary>Guest: the host's world ended — raised so the member's own leave path can run against a world that still exists.</summary>
	void FireRunEndedReceived(RunEndedMsg msg);

	/// <summary>Guest: the host's world ended; the member leaves through the same path it uses for its own exit (no cut is written on its side).</summary>
	event Action<RunEndedMsg>? RunEndedReceived;

	/// <summary>Guest side of the enter-the-world instruction. <paramref name="baselineFollows"/> is the instruction's promise that the run-baseline checkpoint set follows it: the receiver drops the params it still holds (a previous run's) and its generation waits for that set to restore the host's baseline. <paramref name="freshRun"/> distinguishes a new Play-screen start from Continue/re-entry for the native character-choice flow.</summary>
	void FireWorldJoinReceived(bool isTutorial, bool baselineFollows, bool freshRun);

	/// <summary>
	/// Guest: the run-follow REFUSED the join it just received (this member is already in, entering, or
	/// generating a world) — put back the baseline the instruction's drop took. An invite a member does
	/// not follow must not change the params its own generation is using; the host's entry invite reaches
	/// a member that is still following a layer descent for exactly this case.
	/// </summary>
	void CancelWorldJoinBaselineDrop();

	/// <summary>The host epoch already adopted when a world-entry instruction is delivered.</summary>
	ulong CurrentRunEpoch { get; }

	event Action<bool, bool>? WorldJoinReceived;

	/// <summary>
	/// Guest: the entry instruction named a run this side was not serving. The epoch is already adopted
	/// (the instruction owns it); this edge is what tells the adapter that the world it is standing in
	/// belongs to the previous run, so it can leave it and follow the entry instead of driving the old
	/// world under the new run's number.
	/// </summary>
	void FireEntryNamesAnotherRun(ulong runEpoch);

	event Action<ulong>? EntryNamesAnotherRun;

	/// <summary>
	/// Report a locally-performed player attack on a building entity (local
	/// compute): guest → host as a report (the host applies the damage to its
	/// own copy — which rolls the host-side entity drops — and relays), host →
	/// guest as a broadcast relay. The entity is identified by world position
	/// (world entities are generated deterministically on both sides).
	/// <paramref name="playHitSound"/> is true for attack damage (the receiver
	/// replays the entity's own hitSound) and false for silent damage sources
	/// such as cactus collision self-damage (the trigger side plays only the
	/// player-local gore sound, never the entity hitSound).
	/// <paramref name="playHitFlash"/> is true only for a Body.Attack melee hit
	/// (the receiver replays the native red HitFlash); explosion and silent
	/// damage sources leave it false.
	/// </summary>
	void SendBuildingEntityDamaged(NetVector2 pos, float damage, bool playHitSound = true, bool playHitFlash = false, EntityPosition? target = null, float? health = null, SawContact contact = SawContact.None, NetworkEntityId? enemyId = null);

	/// <summary>
	/// Guest: a block was placed locally — record it as an unacknowledged pending
	/// report and send it (the host arbitrates + answers; a swallowed report is
	/// re-reported by the fallback). <paramref name="playerBreak"/> is the write's
	/// own claim, carried on the wire: an air write that is the block-removal half
	/// of a local damage roll says so, so the receiving side presents the break
	/// through the game's own damage roll instead of a silent raw write (see
	/// <see cref="RemoteBreakPresentation"/>).
	/// </summary>
	void SendBlockPlacedReport(int x, int y, ushort block, bool playerBreak);

	/// <summary>Host only: broadcast a placed block to every member except <paramref name="excludeSteamId"/> (0 = everyone — the arbitration relay includes the reporter, whose echo is its acknowledgement). <paramref name="playerBreak"/> rides the write unchanged, so a relayed break stays presentable on every side downstream of the host and an environment write stays silent everywhere.</summary>
	void BroadcastBlockPlaced(ulong excludeSteamId, int x, int y, ushort block, bool playerBreak);

	/// <summary>
	/// Host only: answer a guest's block report with the host's authoritative
	/// block at that cell (first-writer-wins refused the report). The reporter
	/// applies it and drops its pending re-report entry.
	/// </summary>
	void SendBlockPlacedCorrection(ulong targetSteamId, int x, int y, ushort block);
	/// <summary>
	/// Host only: a guest's ABSOLUTE partial-damage report arrived (with its
	/// world/layer stamp) — merge every
	/// row into the GAME's own damage list through the native port (per cell,
	/// never below what this host already holds) and answer every reported cell
	/// with this host's authoritative value (0 = no damage here) by broadcasting
	/// a <c>BlockDamageSnapshot</c> to all members. The answer is what clears the
	/// reporter's pending re-report and converges a third party's copy. A report
	/// whose stamp belongs to another generation is refused before the merge.
	/// </summary>
	void HandleBlockDamageReport(ulong sender, IReadOnlyList<BlockDamageEntryMsg> entries, WorldGenerationMsg? generation);

	void FireBlockPlacedReceived(ulong sender, int x, int y, ushort block, bool playerBreak, WorldGenerationMsg? generation);

	/// <summary>A block write arrived — the message's own presentation claim rides the event, so the apply path can present a relayed break through the game's own damage roll and leave every other write silent (see <see cref="RemoteBreakPresentation"/>).</summary>
	event Action<ulong, int, int, ushort, bool, WorldGenerationRelation>? BlockPlacedReceived;

	void FireBuildingEntityDamagedReceived(BuildingEntityDamagedMsg message);

	/// <summary>A building entity was damaged — apply the damage to the entity at Pos. If <c>playHitSound</c> is true the receiver also replays the entity's own hitSound (attack damage); silent damage sources pass false. If <c>playHitFlash</c> is true the receiver also replays the native red HitFlash (Body.Attack only).</summary>
	event Action<BuildingEntityDamagedMsg>? BuildingEntityDamagedReceived;

	/// <summary>Report a native instant, lockpick or keypad open by the original building identity.</summary>
	bool SendBuildingEntityOpened(EntityPosition target, IReadOnlyList<TrapDropEntryMsg> drops);

	bool FireBuildingEntityOpenedReceived(ulong opener, BuildingEntityOpenedMsg message);

	/// <summary>The host checks the live container and its native drop table before committing the open.</summary>
	event Func<EntityPosition, IReadOnlyList<TrapDropEntryMsg>, bool>? BuildingOpenRequested;

	/// <summary>The host accepts only a matching live openable. A guest can defer until the building starts.</summary>
	event Func<EntityPosition, bool>? BuildingEntityOpenedReceived;

	/// <summary>Host only: everyone enters the world together — arm the start gate (waits for every guest's InWorld, or 30 s). Returns whether anyone is being waited on.</summary>
	bool StartStartGate();

	/// <summary>Host only: a member finished loading (InWorld) — release the gate when all are in, or let a late joiner pass directly.</summary>
	void NotifyMemberInWorld(ulong steamId);

	/// <summary>Host only: a member RE-ASSERTED its InWorld state (its convergence window has not
	/// seen the host's answer) — re-answer with the gate's current verdict. Released → the same
	/// targeted WorldReady a late joiner gets; still armed or no gate at all → nothing (a repeat is
	/// not a new arrival and never releases the gate).</summary>
	void AnswerRepeatInWorld(ulong steamId);

	/// <summary>Host only: the gate is armed (the host is waiting too) — driver pumps this for the 30 s fallback.</summary>
	void MaybeForceStartGate();

	/// <summary>Host only: true while the host itself must wait (frozen + overlay).</summary>
	bool StartGateActive { get; }

	/// <summary>Host only: the gate currently holds a slot for this member.</summary>
	bool IsStartGateWaitingFor(ulong steamId);

	/// <summary>Host only: seconds left until the gate force-releases (0 when not armed).</summary>
	int StartGateRemainingMs { get; }

	void FireWorldReadyReceived();

	event Action? WorldReadyReceived;

	/// <summary>Host only: send the world-entry snapshot-complete marker to one member (sent after the full snapshot group).</summary>
	void SendWorldSnapshotComplete(ulong targetSteamId);

	/// <summary>Guest: the host's world-entry snapshot-complete marker arrived — the full snapshot group has been received.</summary>
	void FireWorldSnapshotCompleteReceived();

	event Action? WorldSnapshotCompleteReceived;

	/// <summary>
	/// Host: the run/layer clocks last read off the live world (the adapter is the only
	/// layer that can read the game's clock and layer timer). <see cref="SendRunFacts"/>
	/// re-reads the live world at its own send point, so this is the last value read or
	/// published, not necessarily the one the next member receives.
	/// </summary>
	RunClockFacts? RunFacts { get; set; }

	/// <summary>Host only: send this host's run/layer clocks to one member (world entry + the 60 s repair group), re-reading the live world at this send point so a joining member gets the total valid at its own entry. Nothing is sent when the live world cannot be read.</summary>
	void SendRunFacts(ulong targetSteamId);

	/// <summary>Guest: the host's run/layer clocks arrived — the message is validated against this side's generation here, then raised for the adapter to apply. <paramref name="layerTimerApplies"/> is false when the message's stamp names another layer of a run this side knows (the clock still applies — it is run-scoped and monotone — the layer timer does not); a stamp that cannot be compared (no run baseline yet) applies both.</summary>
	void FireRunFactsReceived(RunFactsMsg facts);

	event Action<RunFactsMsg, bool>? RunFactsReceived;

	/// <summary>Host only: a block changed after generation (mined/destroyed/built) — upsert it into the damage table.</summary>
	void ReportBlockState(int x, int y, ushort block);

	bool CanEditBlocks(IReadOnlyList<DamagedBlock> changes);
	void PublishBlockEdit(IReadOnlyList<DamagedBlock> changes);

	/// <summary>Host only: a block was restored to its generated baseline — drop it from the damage table.</summary>
	void RemoveBlockState(int x, int y);

	/// <summary>Retire the previous layer once, before capturing a fresh run or descent. Continue keeps its restored tables.</summary>
	void ResetForNewLayer();

	/// <summary>Host only: send the full damage table to one member (on its world entry).</summary>
	void SendBlockStateSnapshot(ulong targetSteamId);

	/// <summary>
	/// Host only: send the partial block-damage records to one member (on its
	/// world entry / reconnect / the 60 s resend). The rows are read from the
	/// GAME's own live list at send time — CUO keeps no second table — so what a
	/// member receives is exactly what this host's gameplay holds, within the
	/// game's own bound. The RECEIVER's list is its own, so a named cell can still
	/// be refused there when that peer holds cells the host never saw; the apply
	/// names the refusal by cell rather than dropping it silently.
	/// </summary>
	void SendBlockDamageSnapshot(ulong targetSteamId);

	/// <summary>Guest: the host's partial block-damage snapshot arrived (world entry / 60 s resend) — apply each entry absolutely, unless the snapshot's stamp belongs to another generation (its rows are cell-keyed, so applying them would write another layer's damage here).</summary>
	void FireBlockDamageSnapshotReceived(IReadOnlyList<BlockDamageEntryMsg> entries, WorldGenerationMsg? generation, bool answersReport);

	event Action<IReadOnlyList<BlockDamageEntryMsg>>? BlockDamageSnapshotReceived;

	void FireBlockStateReceived(IReadOnlyList<DamagedBlock> blocks, WorldGenerationMsg? generation);

	event Action<IReadOnlyList<DamagedBlock>>? BlockStateReceived;

	/// <summary>Host only: an earthquake began — tell the guests to show the effect and re-align their quake timer (timing is synced to the host; every side still breaks its own region, the regions union via the air-write relay).</summary>
	void BroadcastEarthquakeStart(float duration, float nextDelay);

	/// <summary>Guest side: an earthquake began (host timing) — show the effect, re-align the local quake timer.</summary>
	void FireEarthquakeStartReceived(float duration, float nextDelay);

	event Action<float, float>? EarthquakeStartReceived;

	/// <summary>Host only: broadcast the keypad codes (position-keyed Openables) — the game lazy-generates per side otherwise (two codes).</summary>
	void SendKeypadCodes(IReadOnlyList<KeypadEntryMsg> codes);

	/// <summary>Guest: the host's keypad codes arrived — write them onto the local Openables.</summary>
	void FireKeypadCodeReceived(IReadOnlyList<KeypadEntryMsg> codes);

	event Action<IReadOnlyList<KeypadEntryMsg>>? KeypadCodeReceived;

	/// <summary>Host only: broadcast the geyser liquid types (position-keyed GeyserScripts — rolled per-side at generation from the public random stream, the host's roll is the authority).</summary>
	void SendGeyserStateSnapshot(IReadOnlyList<GeyserStateEntryMsg> geysers, ulong? targetSteamId = null);

	/// <summary>Guest: the host's geyser liquid types arrived — write them onto the local GeyserScripts.</summary>
	void FireGeyserStateReceived(IReadOnlyList<GeyserStateEntryMsg> geysers);

	event Action<IReadOnlyList<GeyserStateEntryMsg>>? GeyserStateReceived;

	/// <summary>
	/// Report a locally-triggered world entity event (a trap fired — local
	/// compute): guest → host as a report (the host applies the event to its own
	/// world and relays), host → broadcast to all synced members. On the host,
	/// <paramref name="buildingHealth"/> may carry the trap entity's post-trigger
	/// health so it lands in the same atomic kernel batch.
	/// </summary>
	bool SendEntityEvent(EntityEventMsg msg, float? buildingHealth = null);

	/// <summary>Host only: relay an accepted entity event to the other members (source excluded — it already applied locally).</summary>
	void BroadcastEntityEvent(ulong excludeSteamId, EntityEventMsg msg);

	void FireEntityEventReceived(ulong sender, EntityEventMsg msg);

	/// <summary>An entity event arrived — the receiver applies it (host: to its own world; guest: replay).</summary>
	event Action<ulong, EntityEventMsg>? EntityEventReceived;

	/// <summary>
	/// Report a locally-detonated player-item explosion (dynamite): guest → host
	/// as a report (the host applies the explosion to its own world and relays),
	/// host → broadcast to all synced members. The trigger side's own world
	/// consequences already ran and ride the block/building/item channels; this
	/// event carries the one-shot item id and the detonation position for the
	/// host's apply, the peers' body/visual replay and duplicate suppression.
	/// </summary>
	void SendDynamiteExplosion(ulong itemInstanceId, NetVector2 position);

	/// <summary>Host only: relay an accepted player-item explosion to the other members (source excluded — it already applied locally).</summary>
	void BroadcastDynamiteExplosion(ulong excludeSteamId, ulong itemInstanceId, NetVector2 position);

	void FireDynamiteExplosionReceived(ulong sender, ulong itemInstanceId, NetVector2 position);

	/// <summary>A player-item explosion arrived — the receiver applies it (host: to its own world; guest: replay body/visual).</summary>
	event Action<ulong, ulong, NetVector2>? DynamiteExplosionReceived;

	/// <summary>
	/// Report a locally-spawned player world-blood decal: guest → host as a
	/// report (the host replays it on its own world and relays), host →
	/// broadcast to all synced members. The reporting player's own client
	/// already spawned the transient decal locally.
	/// </summary>
	void SendWorldBloodSpawn(WorldBloodSpawnMsg msg);

	/// <summary>Host only: relay an accepted world-blood decal to the other members (source excluded — it already spawned locally).</summary>
	void BroadcastWorldBloodSpawn(ulong excludeSteamId, WorldBloodSpawnMsg msg);

	void FireWorldBloodSpawnReceived(ulong sender, WorldBloodSpawnMsg msg);

	/// <summary>A world-blood decal arrived — the receiver replays it (host: after a guest report; guest: the host's relay).</summary>
	event Action<ulong, WorldBloodSpawnMsg>? WorldBloodSpawnReceived;

	/// <summary>Host only: record a one-shot trap consumption (position-keyed; Extra rides along for progress-carrying events).</summary>
	void ReportTrapConsumed(EntityEventKind kind, float x, float y, byte extra);

	/// <summary>Host only: record a stateful trap edge into the kernel trap state machine.</summary>
	void ReportTrapState(EntityEventKind kind, float x, float y, byte extra);

	/// <summary>
	/// Host only: record a live trap trigger as one atomic kernel batch. The
	/// batch carries the one-shot consumption (when applicable), the trap
	/// state-machine transition (when the kind has a state profile), an
	/// optional destroyed-building health observation, and any destructive-trap
	/// item drops collected by the triggering side — all in one composite.
	/// Returns true on commit or when a visual-only event needs no facts.
	/// A false result forbids both relay and drop presentation.
	/// </summary>
	bool ReportTrapEvent(EntityEventKind kind, float x, float y, byte extra, float? buildingHealth = null, IReadOnlyList<BuildingEntityHealthEntryMsg>? additionalHealth = null, IReadOnlyList<TrapDropEntryMsg>? drops = null, ulong? dropActor = null);

	/// <summary>
	/// Report a runtime world-entity creation (outside generation — the spawn
	/// command): guest → host as a report (the host creates its own copy and
	/// relays), host → broadcast to all synced members.
	/// </summary>
	void SendEntitySpawned(EntitySpawnedMsg msg);

	void FireEntitySpawnedReceived(ulong sender, EntitySpawnedMsg msg);

	/// <summary>Report door readiness as guest, or publish the door state as host.</summary>
	void SendLabGuardDoor(LabGuardDoorMsg msg, ulong requester = 0);

	void FireLabGuardDoorReceived(ulong sender, LabGuardDoorMsg msg);

	event Action<ulong, LabGuardDoorMsg>? LabGuardDoorReceived;

	void SendCeilingTurretShot(CeilingTurretShotMsg msg);

	void FireCeilingTurretShotReceived(CeilingTurretShotMsg msg);

	event Action<CeilingTurretShotMsg>? CeilingTurretShotReceived;

	/// <summary>An entity-creation report arrived — the receiver creates its own copy (host: then relays; guest: remote apply).</summary>
	event Action<ulong, EntitySpawnedMsg>? EntitySpawnedReceived;

	/// <summary>
	/// Host only: the adapter could not materialize a reported creation locally
	/// (its content set lacks the prefab/template). The corrected accept-first
	/// precondition REJECTS it — the host can never own the creation, so it is
	/// neither recorded nor relayed, and the reporter is answered with
	/// <see cref="NetMsg.RuntimeEntityRejected"/> so its re-report stops and
	/// its local copy dies (an accepted-but-unowned creation has no owner whose
	/// death could ever retract it).
	/// </summary>
	void ReportEntitySpawnUnmaterialized(ulong sender, EntitySpawnedMsg msg);

	/// <summary>Guest: the host rejected a creation this side reported — the reporter's own creation key is the only one acted on.</summary>
	void FireRuntimeEntityRejectedReceived(ulong sender, RuntimeEntityRejectedMsg msg);

	/// <summary>
	/// Guest: the host rejected a creation this side reported. The channel drops
	/// the matching pending re-report; the adapter destroys the local copy
	/// through the entity death funnel. Never raised for another creator's key.
	/// </summary>
	event Action<RuntimeEntityKey, RuntimeEntityRejectReason>? RuntimeEntityRejectedReceived;

	/// <summary>Host only: send the accepted runtime-entity creation table to one member (world entry, or the 60 s cycle) — the recovery source for a swallowed creation report or relay.</summary>
	void SendRuntimeEntitySnapshot(ulong targetSteamId);

	/// <summary>Guest: the host's absolute runtime-entity table arrived — apply every entry through the live creation path (create missing, bind existing by creation key) and acknowledge the matching pending reports (the animal key list acknowledges without materializing).</summary>
	void FireRuntimeEntitySnapshotReceived(ulong sender, RuntimeEntitySnapshotMsg snapshot);

	/// <summary>Either side: a runtime-created entity's local copy died — drop its accepted record / animal acknowledgement (host) or its pending re-report (guest); a dead entity must never be resurrected by a later re-broadcast.</summary>
	void ReportRuntimeEntityDestroyed(RuntimeEntityKey key);

	/// <summary>Guest: a new world/layer baseline was applied — drop every unacknowledged creation report from the previous world.</summary>
	void ResetPendingEntityReports();

	/// <summary>Host only: a new world layer is generating — the accepted runtime-entity creation table starts empty again.</summary>
	void ResetRuntimeEntities();

	/// <summary>Host only: record an opened lockable entity at a world position (a kernel WorldEntities fact).</summary>
	bool ReportOpenedEntity(EntityPosition target);

	/// <summary>Host only: record a damaged building entity's current health at a world position (a kernel WorldEntities fact).</summary>
	void ReportBuildingEntityHealth(float x, float y, float health, EntityPosition? target = null);

	/// <summary>
	/// Host only: record one generated trap entity (the adapter's scanner reports
	/// it on the generation-finished edge). <paramref name="creationKey"/> is set
	/// when the host's own copy carries a runtime-creation marker, so the guest's
	/// materialized copy can hold the same identity and the runtime-entity
	/// snapshot binds it by key instead of proximity.
	/// </summary>
	void ReportTrapLayout(EntityEventKind kind, float x, float y, string prefabName, RuntimeEntityKeyMsg? creationKey = null);

	/// <summary>
	/// Host only: replace the whole trap-layout table with a fresh scan of the
	/// live scene. The in-session repair re-derives the table this way right
	/// before it re-sends the layout, so an entity the world has since removed
	/// cannot come back from a generation-time record. Returns false when the
	/// replace did not happen (not the host, or the empty-scan fail-safe refused
	/// it) so the caller can log the refusing branch.
	/// </summary>
	bool ReplaceTrapLayout(IReadOnlyList<TrapLayoutEntryMsg> entries);

	/// <summary>Host only: send the trap layout to one member (on its world entry, or on the in-session repair).</summary>
	void SendTrapLayoutSnapshot(ulong targetSteamId);

	/// <summary>Guest: the host's trap layout arrived — align the local world (materialize missing, destroy surplus). A snapshot of another world/layer generation is refused before this seam fires.</summary>
	void FireTrapLayoutReceived(ulong sender, WorldGenerationMsg? generation, IReadOnlyList<TrapLayoutEntryMsg> entries);

	event Action<IReadOnlyList<TrapLayoutEntryMsg>>? TrapLayoutReceived;

	/// <summary>Host only: commit a coarse fluid-region summary (world chunk totals/types) into the kernel fluid checkpoint.</summary>
	void ReportFluidRegions(IReadOnlyList<FluidRegionSummary> regions);

	/// <summary>Guest: the rebuilt kernel fluid-region facts (empty on host).</summary>
	IReadOnlyList<FluidRegionState> FluidRegionFacts { get; }

	/// <summary>Guest: raised after a checkpoint restore/applied batch rebuilds the kernel fluid-region view.</summary>
	event Action<IReadOnlyList<FluidRegionState>>? FluidRegionsProjected;

	/// <summary>Host only: stream an absolute RLE fluid-grid region to one member (the host simulates the world fluid alone — the guests render the streamed regions).</summary>
	void SendFluidRegion(ulong targetSteamId, FluidRegionMsg msg);

	/// <summary>Guest: the host's fluid region arrived — apply it onto the local grid.</summary>
	void FireFluidRegionReceived(FluidRegionMsg msg);

	event Action<FluidRegionMsg>? FluidRegionReceived;

	/// <summary>
	/// Report a locally-performed fluid interaction (drinking — the cell was
	/// consumed): guest → host as a report (the host executes on its own grid
	/// and relays), host → broadcast to all synced members.
	/// </summary>
	void SendFluidInteraction(FluidInteractionMsg msg);

	/// <summary>Host only: relay an executed fluid interaction to the other members (source excluded — it already applied locally).</summary>
	void BroadcastFluidInteraction(ulong excludeSteamId, FluidInteractionMsg msg);

	void FireFluidInteractionReceived(ulong sender, FluidInteractionMsg msg);

	/// <summary>A fluid interaction arrived — the receiver applies it (host: to its own grid, then relays; guest: clear the cell).</summary>
	event Action<ulong, FluidInteractionMsg>? FluidInteractionReceived;

	/// <summary>Host only: send one transient fluid-presentation event (water push / waterflow sound) to one member.</summary>
	void SendFluidPresentation(ulong targetSteamId, FluidPresentationMsg msg);

	/// <summary>Guest: the host's fluid-presentation event arrived — replay the transient water push / waterflow sound.</summary>
	void FireFluidPresentationReceived(FluidPresentationMsg msg);

	event Action<FluidPresentationMsg>? FluidPresentationReceived;

	/// <summary>Host only: send one trader's authoritative state to one member (world entry, the 5 s fallback).</summary>
	void SendTraderState(ulong targetSteamId, TraderStateMsg msg);

	/// <summary>Host only: broadcast one trader's authoritative state to every member (an interaction just changed it — the acting side included, its local state was provisional).</summary>
	void BroadcastTraderState(TraderStateMsg msg);

	/// <summary>Guest: a trader's authoritative state arrived — apply the full overwrite.</summary>
	void FireTraderStateReceived(TraderStateMsg msg);

	event Action<TraderStateMsg>? TraderStateReceived;

	/// <summary>Report a locally-executed trader interaction (guest → host — the host executes the trader-side change and broadcasts the state).</summary>
	void SendTraderAction(TraderActionMsg msg);

	/// <summary>Host: a guest's trader interaction arrived — execute the trader-side change and broadcast the state.</summary>
	void FireTraderActionReceived(ulong sender, TraderActionMsg msg);

	event Action<ulong, TraderActionMsg>? TraderActionReceived;

	/// <summary>Guest: send a trader-recruit request (the acting side has already
	/// located its nearest trader; the host owns the trade gates + the revive).</summary>
	void SendTraderRecruitRequest(TraderRecruitRequestMsg msg);

	/// <summary>Host: a guest's trader-recruit request arrived.</summary>
	void FireTraderRecruitRequestReceived(ulong sender, TraderRecruitRequestMsg msg);

	event Action<ulong, TraderRecruitRequestMsg>? TraderRecruitRequestReceived;

	/// <summary>Host only: send the authoritative post-revive body state to the revived player.</summary>
	void SendTraderRecruitResult(ulong targetSteamId, TraderRecruitResultMsg msg);

	/// <summary>Guest: the host's trader-recruit result arrived — apply the revive to the local body.</summary>
	void FireTraderRecruitResultReceived(TraderRecruitResultMsg msg);

	event Action<TraderRecruitResultMsg>? TraderRecruitResultReceived;

	/// <summary>Report/broadcast a hostile trader swing presentation (guest → host report; host → all guests).</summary>
	void SendTraderSwing(TraderSwingMsg msg);

	/// <summary>A hostile trader swing arrived (report or relay) — the receiver replays the animation on its same-position trader.</summary>
	void FireTraderSwingReceived(ulong sender, TraderSwingMsg msg);

	event Action<ulong, TraderSwingMsg>? TraderSwingReceived;

	/// <summary>Guest: report a locally-spoken player bubble to the host.</summary>
	void SendSpeech(SpeechMsg msg);

	/// <summary>Host only: fan out a bubble (0 = every member — a trader bubble; else the source excluded — a player bubble).</summary>
	void BroadcastSpeech(ulong excludeSteamId, SpeechMsg msg);

	/// <summary>A bubble arrived: a player's report on the host, a relay on the guests.</summary>
	void FireSpeechReceived(ulong sender, SpeechMsg msg);

	event Action<ulong, SpeechMsg>? SpeechReceived;

	/// <summary>Host/solo: the current authoritative radiation-line state (the
	/// active/timeGone snapshot a world-entry/reconnect fan-out sends).</summary>
	RadiationLineStateMsg? RadiationLineState { get; }

	/// <summary>Host/solo: keep the current radiation-line state as the
	/// world-entry snapshot source. No wire send; a later lobby conversion
	/// reuses this snapshot before the host's first live broadcast.</summary>
	void SetRadiationLineState(RadiationLineStateMsg state);

	/// <summary>Host only: broadcast the authoritative radiation-line state —
	/// the world boundary is host-owned and every side must see the same line.</summary>
	void BroadcastRadiationLineState(RadiationLineStateMsg state);

	/// <summary>Host only: send the current radiation-line state to one member
	/// (world entry / reconnect backfill).</summary>
	void SendRadiationLineState(ulong targetSteamId);

	/// <summary>Guest: the host's radiation-line state arrived — apply it to
	/// the local line (and let the local Update continue per-frame between
	/// resends).</summary>
	void FireRadiationLineStateReceived(RadiationLineStateMsg state);

	event Action<RadiationLineStateMsg>? RadiationLineStateReceived;
}
