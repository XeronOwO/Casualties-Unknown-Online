using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Protocol.Wire;

/// <summary>
/// Wire form of the authoritative World/Run baseline. It carries the host's
/// Random.state capture and typed run settings so guests replay the same run's
/// world-generation stream.
/// </summary>
[ProtoContract]
public sealed class WireRunState
{
	[ProtoMember(1)]
	public ulong RunId { get; set; }

	[ProtoMember(2)]
	public byte[] RandomState { get; set; } = [];

	[ProtoMember(3)]
	public uint BiomeOverride { get; set; }

	[ProtoMember(4)]
	public uint BiomeDepth { get; set; }

	[ProtoMember(5)]
	public int TotalTraveled { get; set; }

	[ProtoMember(6)]
	public bool LoadedRun { get; set; }

	[ProtoMember(7)]
	public List<WireRunSetting> RunSettings { get; set; } = [];

	[ProtoMember(8)]
	public int LayerIndex { get; set; }

	/// <summary>
	/// The run's accumulated loot multiplier at the generation boundary. Null =
	/// the sender predates the field (or has not generated a layer yet), which
	/// means the game's own starting 1f — never a guessed non-neutral value.
	/// </summary>
	[ProtoMember(9)]
	public float? LootRarityMultiplier { get; set; }

	/// <summary>The same for the trap multiplier (see <see cref="LootRarityMultiplier"/>).</summary>
	[ProtoMember(10)]
	public float? TrapRarityMultiplier { get; set; }

	/// <summary>
	/// The ending the run resolved to, as <c>RunEnding</c>'s byte value (0 = none).
	/// The run row has to carry it so a member that restores the archive plays the
	/// host's ending, and a sender that predates the field sends 0 — no ending yet,
	/// the same value the field defaults to.
	/// </summary>
	[ProtoMember(11)]
	public byte Ending { get; set; }

	/// <summary>Completed native Blue Heart resets.</summary>
	[ProtoMember(12)]
	public int EndlessLoops { get; set; }

	/// <summary>The host's route at generation time determines chip placement and the modifier pool.</summary>
	[ProtoMember(13)]
	public bool IsMercRun { get; set; }

	[ProtoMember(14)]
	public int? ModifierIndex { get; set; }

	[ProtoMember(15)]
	public byte[]? ModifierInitializationState { get; set; }

	[ProtoMember(16)]
	public ulong? MercenaryActivator { get; set; }

	/// <summary>Stable player identities assigned to the personal Merc story at the surface exit.</summary>
	[ProtoMember(17)]
	public List<ulong> MercenaryEndingPlayers { get; set; } = [];

	/// <summary>The run's wall-hole sky and rain sample, independent of later terrain draws.</summary>
	[ProtoMember(18)]
	public uint SkySample { get; set; }

	[ProtoMember(19)]
	public List<WireLayerModifierChange> ModifierChanges { get; set; } = [];

	[ProtoMember(20)]
	public uint WorldSeed { get; set; }

	[ProtoMember(21)]
	public byte GenerationSeason { get; set; }

	[ProtoMember(22)]
	public int GeneratorVersion { get; set; }

	[ProtoMember(23)]
	public bool PreserveDryLiquids { get; set; }
}
