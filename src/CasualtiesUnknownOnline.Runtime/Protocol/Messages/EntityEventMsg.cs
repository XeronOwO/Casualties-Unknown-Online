using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using ProtoBuf;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// A world entity event (trap trigger / mechanism state transition).
/// The triggering player reports the native effect. The host validates its
/// generation and commits shared facts before relaying the effect to everyone
/// except the source. Only the committed batch projects items. Dedicated
/// mechanism intents (repair, fan, scrap and charger) use their own judgments.
/// </summary>
[ProtoContract]
public sealed class EntityEventMsg
{
	[ProtoMember(1)]
	public EntityEventKind Kind { get; set; }

	/// <summary>The entity's world position (the trap's own transform).</summary>
	[ProtoMember(2)]
	public NetVector2Msg Position { get; set; } = new();

	/// <summary>
	/// Kind-specific data. LifepodHeatChanged = heatState 0/1/2.
	/// JumpPadLaunched = limb 0 or loose object 1 (host only).
	/// KeypadPressed = native beep 0..9. TurretFired = on-screen 0 or off-screen 1.
	/// 0 when the kind carries nothing.
	/// </summary>
	[ProtoMember(3)]
	public byte Extra { get; set; }

	/// <summary>
	/// How long ago the event fired — the late-joiner snapshot's replay anchor.
	/// 0 on live events (the transition just happened); the trap-state snapshot
	/// carries the true elapsed so a state-family replay lands at the CURRENT
	/// state instead of re-running the whole animation (a door opened minutes
	/// ago replays as already open, not as opening — and one that opened 4 s
	/// ago replays mid-animation).
	/// </summary>
	[ProtoMember(4)]
	public float ElapsedSeconds { get; set; }

	/// <summary>
	/// Items dropped by the destructive trap/building-entity death on the
	/// triggering side. Empty on ordinary/live replay events; when present the
	/// host folds these spawns into the same atomic trap composite.
	/// </summary>
	[ProtoMember(5)]
	public List<TrapDropEntryMsg> Drops { get; set; } = [];

	/// <summary>The original identity of a runtime entity, even after it moves.</summary>
	[ProtoMember(6)]
	public RuntimeEntityKeyMsg? CreationKey { get; set; }

	/// <summary>The run and layer where a live report originated.</summary>
	[ProtoMember(7)]
	public WorldGenerationMsg? Generation { get; set; }

	/// <summary>For a stock fan, Position is the exact original mount within its cell.</summary>
	[ProtoMember(8)]
	public bool ExactPlacement { get; set; }

	/// <summary>Guest-to-host ordinary drill pod repair intent. Never a live result.</summary>
	[ProtoMember(9)]
	public ulong RepairKitId { get; set; }

	/// <summary>Guest intent only. The host reads condition from the exact carried scrap.</summary>
	[ProtoMember(10)]
	public ulong ScrapItemId { get; set; }

	/// <summary>Guest insertion intent. Only the host chooses a free socket and commits the first gift.</summary>
	[ProtoMember(11)]
	public ulong BatteryItemId { get; set; }

	/// <summary>Reject an old insert even after the player takes the same battery back.</summary>
	[ProtoMember(12)]
	public ulong BatteryRevision { get; set; }

	/// <summary>Native unstable crystal explosion centre. Position always names the original mount.</summary>
	[ProtoMember(13)]
	public NetVector2Msg? BlastPoint { get; set; }

	/// <summary>Only the host's committed world fact supplies the exchange. A client sends just the contact.</summary>
	[ProtoIgnore]
	public CrystalExchange? Exchange { get; set; }

	/// <summary>Local checkpoint projection only. The paid amount travels in the kernel fact.</summary>
	[ProtoIgnore]
	public float ScrapAmount { get; set; }
}
