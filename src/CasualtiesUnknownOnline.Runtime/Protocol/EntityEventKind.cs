namespace CasualtiesUnknownOnline.Runtime.Protocol;

/// <summary>
/// World entity event kinds — one enum for the whole trap/mechanism event
/// channel. The message carries only the position key + this kind (+ Extra
/// for kind-specific data), never full effect parameters: the explosion
/// constants etc. are compile-time values both sides share, and the receiver
/// derives them from the kind (data-driven replay registry in the adapter).
/// Values start at 1 — protobuf omits zero, and Kind is never "unset".
/// </summary>
public enum EntityEventKind : byte
{
	MinePressed = 31, // landmine pressed: the 0.8 s pre-explosion visual (MineScript.OnCollisionEnter2D: pressed=true + mine sound + pressedSprite) — transient one-way edge; MineExploded remains the durable consumption
	MineExploded = 1, // landmine triggered: pressed → 0.8 s → explosion + entity destroyed (chain explosions included)
	SpikeStabbed = 2, // spikestabber: Stab() ran — one-shot activated state
	BearTrapClamped = 3, // beartrap closed on a limb
	BarbedFenceHit = 4, // barbedwirefence: a hit happened (hitSprite + sound)
	CoilShocked = 5, // coil: an electric shock was delivered
	CactusHit = 6, // cactus: a body bumped it
	JumpPadLaunched = 7, // jumppad: launched something
	StalactiteDropped = 8, // stalactite: dropped off the ceiling (one-shot)
	GeyserActivated = 9, // geyser: rumble → liquid eruption (the liquid type is a generation-time initial condition — GeyserStateSnapshot; Extra unused)
	SoundCannonFired = 10, // soundcannon: fired (one-shot spent)
	TurretFired = 11, // turret: shot a beam (visual only)
	TurretSelfDestructed = 12, // turret: health < 350 countdown finished — explosion + destroyed
	CrystalElectricShocked = 13, // electric crystal: shocked a toucher
	CrystalFragileBroken = 14, // fragile crystal: broken (one-shot)
	CaveTicksSpawned = 15, // cave-tick nest: hatched (one-shot; the spiders ride the EntitySpawned channel + runtime enemy binding)
	BananaPlantSlip = 16, // banana plant: someone slipped on it
	GrabberGrabbed = 17, // grabber plant: grabbed a body
	BearTrapReleased = 18, // released the limb; the single-use trigger remains spent
	ShuttleDoorOpened = 19, // life-pod shuttle door: a body entered the trigger — the doors open (ShuttleStartOpen; a pure animation entity, not a BuildingEntity)
	LifepodHeatChanged = 20, // life-pod heat button (LifepodButton type 0) — Extra = heatState 0/1/2; repeatable
	LifepodShowerActivated = 21, // life-pod shower button (LifepodButton type 1) — one-shot activated
	BioTerminalUnlocked = 22, // blood terminal unlocked (Backgroundify: terminal + nearby reinforceddoors) — one-shot
	ScrapEaterProgress = 23, // Guest payment intent; exact progress and item debit travel together in a committed batch.
	MedStationHealed = 24, // med station triggered (didHeal + laser anim + heal) — one-shot
	BatteryInserted = 25, // BatteryItemId requests insertion; committed item location names the socket, consumption marks the first gift.
	CrystalUnstableExploded = 26, // unstable crystal: touched → 5 s ticking → explosion + destroyed (CrystalUnstable.cs:40-64; the 5 s pre-explosion ticking is a recorded replay gap, same as the mine's 0.8 s press) — one-shot
	CrystalMetamorphicTriggered = 27, // metamorphic crystal: touched → FlashBrief + health = 0 + 1..4 drops + laugh (CrystalMetamorphic.cs:16-35); the DROPS are the trigger side's item-domain fact and the entity half (the effect's activated latch + the death as a remote death) is mirrored by the replay — the kind is deliberately NOT in TrapDamageProfiles, so no destroyed-health row rides the trigger batch — one-shot
	CrystalShySwapped = 28, // The first eligible Ground collider can be the crystal itself.
	CrystalEMPActivated = 29, // EMP crystal: touched → battery drain + white flash + shake (CrystalEMP.cs:14-35; the battery effects ride the item domain, the darkening runs on the crystal's own Update) — one-shot
	CrystalMimicTriggered = 30, // mimic crystal: touched/attacked → activated latch + observerlaugh + crystalenemy spawns (the enemies ride EntitySpawned + EnemyRuntimeSpawn; this syncs the one-shot latch)
	CrystalUnstableTicked = 32, // unstable crystal: touched/hit → the 5 s pre-explosion ticking starts (StartTimer: timerStarted=true + crystaltick sound + glow ramp + jitter, CrystalUnstable.cs:31-37/40-64) — transient one-way edge; CrystalUnstableExploded remains the durable consumption
	CrystalTeleportTriggered = 33, // teleport crystal: touched → local body teleport + observerlaugh + FlashBrief (CrystalTeleport.cs:14-38) — repeatable (no latch); the body position/consciousness/shock/velocity ride the 20 Hz player stream, this event carries the observable 2D laugh + camera-flash replay
	FanBladesChanged = 34, // Extra is the observed blade on a request and the complete broken-blade mask on a host commit.
	LaserDroneMounted = 35, // Layout entry for a stock laser drone's original mount.
	DrillPodRepaired = 36, // Paid repair of this ordinary pod; also identifies its layout entry.
	GroundGlassConsumed = 37, // Only the runtime shard disappears. The stepping player owns the contact effects.
	CrystalHealingUsed = 38,
	CrystalKineticLaunched = 39,
	SoundCannonCharging = 40, // Nearby warning only. Firing and personal injury are separate.
	KeypadPressed = 41, // Airdrop key tone. Extra is the native beep number, including zero for clear.
	GunMineFired = 42, // Native shot and reload on the triggering client. Only the live cue travels.
}
