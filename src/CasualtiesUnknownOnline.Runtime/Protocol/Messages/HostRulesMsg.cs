using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Host → member: the host's host-rule values, ABSOLUTE — one field per rule in
/// <see cref="HostRuleSet"/>, the whole set every time, never a delta. A member that
/// missed one of these is put right by the next one, so the world-entry group, the
/// in-session repair group and a re-announcement all converge without bookkeeping.
///
/// <para>
/// It carries the rules whose values a member's client reads (the census decides
/// which, <c>HostRuleCensus</c>): its screen, its console and its own local gestures.
/// A rule only the host executes is not sent at all, and a rule that is not
/// classified does not reach this message by being forgotten.
/// </para>
///
/// <para>
/// Protobuf omits a field at its default, so an absent member reads back as the
/// default value — which is correct here precisely because the message is absolute:
/// "false" and "0" are values a host may hold, and the receiver writes every field it
/// receives over its whole stored set rather than merging what happened to arrive.
/// </para>
/// </summary>
[ProtoContract]
public sealed class HostRulesMsg
{
	[ProtoMember(3)]
	public bool AllowLateJoin { get; set; }

	/// <summary>The three-way remote-backpack access level, as its enum value (allow / unconscious_or_dead / deny).</summary>
	[ProtoMember(4)]
	public int RemoteBackpackAccess { get; set; }

	[ProtoMember(5)]
	public bool AllowMemberCheatVerbs { get; set; }

	[ProtoMember(6)]
	public bool WidenRunSettings { get; set; }

	[ProtoMember(7)]
	public float PiggybackWeightMultiplier { get; set; }

	/// <summary>The three-way parity level, as its enum value (allow / warn / require).</summary>
	[ProtoMember(8)]
	public int NativeBindingParity { get; set; }

	[ProtoMember(9)]
	public bool SaveInventory { get; set; }

	[ProtoMember(10)]
	public bool ReviveFromTrader { get; set; }

	[ProtoMember(11)]
	public bool ReviveOnNextLevel { get; set; }

	[ProtoMember(12)]
	public bool Permadeath { get; set; }

	[ProtoMember(13)]
	public bool RadiationLineStopsAboveTheFloor { get; set; }

	/// <summary>
	/// The share of living players that must finish a layer before the host's end-of-layer panel shows its choices
	/// (0..1). Announced like every other rule: a member's Admin page renders it, and the host's `/gamerule` readers
	/// (including an op'd member) compare the value in force.
	/// </summary>
	[ProtoMember(14)]
	public float LayerCompleteLivingShare { get; set; }

	/// <summary>
	/// The cross-player push/shove switch. Announced like every other rule because a member's own client refuses
	/// the gesture first; the host judges it again on the request.
	/// </summary>
	[ProtoMember(15)]
	public bool AllowPush { get; set; }

	/// <summary>The carrying switch: on, the game's own carrier/carried state preconditions are waived.</summary>
	[ProtoMember(16)]
	public bool AllowAlwaysCarry { get; set; }

	/// <summary>Who may make manual shared world-speed changes (disabled / host_only / anyone).</summary>
	[ProtoMember(17)]
	public int ManualWorldSpeedPermission { get; set; }

	[ProtoMember(18)]
	public float EnergyRecoveryRate { get; set; }

	[ProtoMember(19)]
	public bool AllowVoluntaryWake { get; set; }

	[ProtoMember(20)]
	public bool AllowSleepWhileRiding { get; set; }

	[ProtoMember(21)]
	public bool AllowSpectating { get; set; }

	[ProtoMember(22)]
	public bool AllowSpectatorFreeCamera { get; set; }

	[ProtoMember(23)]
	public bool SpectatorMirrorEffects { get; set; }

	[ProtoMember(24)]
	public bool ShareBlueprintUnlocks { get; set; }

	/// <summary>Dynamic rules are separate from the built-in host rule census.</summary>
	[ProtoMember(25)]
	internal List<ModRuleValueMsg> ModRules { get; set; } = [];

	[ProtoMember(26)]
	public bool PvpEnabled { get; set; }

	[ProtoMember(27)]
	public ulong PvpActivationId { get; set; }

	[ProtoMember(28)]
	public int SleepAcceleration { get; set; }

	/// <summary>The wire form of one rule set (the sender's mapping).</summary>
	public static HostRulesMsg From(HostRuleSet set) => new()
	{
		AllowLateJoin = set.AllowLateJoin,
		RemoteBackpackAccess = (int)set.RemoteBackpackAccess,
		AllowMemberCheatVerbs = set.AllowMemberCheatVerbs,
		WidenRunSettings = set.WidenRunSettings,
		PiggybackWeightMultiplier = set.PiggybackWeightMultiplier,
		NativeBindingParity = (int)set.NativeBindingParity,
		SaveInventory = set.SaveInventory,
		ReviveFromTrader = set.ReviveFromTrader,
		ReviveOnNextLevel = set.ReviveOnNextLevel,
		Permadeath = set.Permadeath,
		RadiationLineStopsAboveTheFloor = set.RadiationLineStopsAboveTheFloor,
		LayerCompleteLivingShare = set.LayerCompleteLivingShare,
		AllowPush = set.AllowPush,
		AllowAlwaysCarry = set.AllowAlwaysCarry,
		ManualWorldSpeedPermission = (int)set.ManualWorldSpeedPermission,
		SleepAcceleration = (int)set.SleepAcceleration,
		EnergyRecoveryRate = set.EnergyRecoveryRate,
		AllowVoluntaryWake = set.AllowVoluntaryWake,
		AllowSleepWhileRiding = set.AllowSleepWhileRiding,
		AllowSpectating = set.AllowSpectating,
		AllowSpectatorFreeCamera = set.AllowSpectatorFreeCamera,
		SpectatorMirrorEffects = set.SpectatorMirrorEffects,
		ShareBlueprintUnlocks = set.ShareBlueprintUnlocks,
		PvpEnabled = set.PvpEnabled,
	};

	/// <summary>The rule set this message carries (the receiver's mapping).</summary>
	public HostRuleSet ToSet() => new(
		AllowLateJoin,
		(RemoteBackpackAccess)RemoteBackpackAccess,
		AllowMemberCheatVerbs,
		WidenRunSettings,
		PiggybackWeightMultiplier,
		(NativeBindingParity)NativeBindingParity,
		SaveInventory,
		ReviveFromTrader,
		ReviveOnNextLevel,
		Permadeath,
		RadiationLineStopsAboveTheFloor,
		LayerCompleteLivingShare,
		AllowPush,
		AllowAlwaysCarry,
		(ManualWorldSpeedAccess)ManualWorldSpeedPermission,
		EnergyRecoveryRate,
		AllowVoluntaryWake,
		AllowSleepWhileRiding,
		AllowSpectating,
		AllowSpectatorFreeCamera,
		SpectatorMirrorEffects,
		ShareBlueprintUnlocks,
		PvpEnabled,
		(SleepAccelerationMode)SleepAcceleration);

	/// <summary>
	/// Why this announcement cannot be applied, or null when it is well formed. The
	/// fields that carry a CLOSED set are checked: a level this build does not know is
	/// refused WHOLE rather than clamped, because the receiver keeps the set it holds (or
	/// none) and names the value — a member that quietly read a neighbouring level would
	/// render the wrong rule, and both the Admin summary and the member card index the
	/// level straight into their label list.
	/// </summary>
	public string? Malformed()
	{
		if (ModRules == null || ModRules.Count > ModRuleValueMsg.MaxCount)
		{
			return "invalid mod rule count";
		}
		var seen = new HashSet<(string, string)>();
		foreach (var rule in ModRules)
		{
			if (rule == null || string.IsNullOrWhiteSpace(rule.ModId) || rule.ModId.Length > ModRuleValueMsg.MaxName
				|| string.IsNullOrWhiteSpace(rule.Key) || rule.Key.Length > ModRuleValueMsg.MaxName
				|| rule.Value == null || rule.Value.Length > ModRuleValueMsg.MaxValue
				|| !seen.Add((rule.ModId, rule.Key)))
			{
				return "invalid or duplicate mod rule";
			}
		}

		if (!Enum.IsDefined(typeof(NativeBindingParity), NativeBindingParity))
		{
			return $"NativeBindingParity={NativeBindingParity} is not a level this build knows (allow / warn / require)";
		}

		if (!Enum.IsDefined(typeof(RemoteBackpackAccess), RemoteBackpackAccess))
		{
			return $"RemoteBackpackAccess={RemoteBackpackAccess} is not a level this build knows (allow / unconscious_or_dead / deny)";
		}

		if (!Enum.IsDefined(typeof(SleepAccelerationMode), SleepAcceleration))
		{
			return $"SleepAcceleration={SleepAcceleration} is not a known mode (unconscious / sleeping / never)";
		}

		if (!Enum.IsDefined(typeof(ManualWorldSpeedAccess), ManualWorldSpeedPermission))
		{
			return $"ManualWorldSpeedPermission={ManualWorldSpeedPermission} is not a level this build knows (disabled / host_only / anyone)";
		}

		var range = HostRuleCensus.Of(HostRuleId.EnergyRecoveryRate).Range!.Value;
		return EnergyRecoveryRate >= range.Minimum && EnergyRecoveryRate <= range.Maximum
			? null
			: $"EnergyRecoveryRate={EnergyRecoveryRate} must be between {range.Minimum} and {range.Maximum}";
	}
}
