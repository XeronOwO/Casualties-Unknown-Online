using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Host → client: the host-computed continuous bleeding row for one player (the 2026-10-18
/// ruling — the host owns the continuous value, the affected client judges the events and
/// applies the row).
///
/// <para>
/// What it carries is ONLY the three values the host owns: the body's blood volume, the body-level
/// bleeding speed the panel reads, and each limb's bleed amount. Everything that is random or
/// terminal — infection, internal-bleeding rolls, death, unconsciousness, a broken limb — never
/// rides this message; those stay with the affected client's events.
/// </para>
///
/// <para>
/// <see cref="RefusedField"/> is the answer half of the store's report refusal: when the host
/// refused the owner's latest character report for a non-finite physiological field, the row names
/// that field so the client learns why its reports are not being used. It is empty while the host
/// is not refusing the member. The host's values still apply — the refusal is not a state channel.
/// </para>
///
/// <para>
/// The receiver applies the row to its own live body (the only body it may write); a row naming
/// another player is dropped there, because that player's own client is the one applying it. It
/// is UNRELIABLE on purpose: the next row is 100 ms away and repairs a lost one, which is
/// decision 2's rule for a self-healing fact.
/// </para>
/// </summary>
[ProtoContract]
public sealed class PlayerVitalsMsg
{
	/// <summary>The player this row belongs to (the host's own SteamId names the host's body).</summary>
	[ProtoMember(1)]
	public ulong SteamId { get; set; }

	/// <summary>The host-computed blood volume (<c>Body.bloodVolume</c>).</summary>
	[ProtoMember(2)]
	public float BloodVolume { get; set; }

	/// <summary>The host-computed body bleeding speed (<c>Body.totalBleedSpeed</c>), for the panel's l/m line.</summary>
	[ProtoMember(3)]
	public float TotalBleedSpeed { get; set; }

	/// <summary>The per-limb bleed amounts the host owns, by native limb index.</summary>
	[ProtoMember(4)]
	public List<PlayerLimbBleedMsg> Limbs { get; set; } = [];

	/// <summary>
	/// The physiological field the host refused the owner's latest report for, or empty when no
	/// report is being refused. The row still carries the host's values; this is the named answer
	/// the refusal owes the reporter.
	/// </summary>
	[ProtoMember(5)]
	public string RefusedField { get; set; } = "";

	/// <summary>Last reliable limb event judged before the host sampled this player's bleeding.</summary>
	[ProtoMember(6)] public ulong LimbSequence { get; set; }

	/// <summary>The latest reset the host has applied to this member's body.</summary>
	[ProtoMember(7)] public ulong HealInstructionId { get; set; }
}
