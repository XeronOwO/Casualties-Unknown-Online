using System;
using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.Session.HostRules;

/// <summary>
/// The host-rule census: one row per rule, answering the ONE question that decides
/// whether a rule travels — does a member's client read it?
///
/// <para>
/// A rule only the host executes needs no replication; a rule whose value a member's
/// screen, console or local gesture reads does. The question is answered here, per
/// rule, and kept answered: <see cref="Of"/> throws for a rule this table does not
/// name, and the census gate reflects <see cref="IHostRules"/> and fails when a rule
/// is missing, so a rule added later cannot skip the question by never being asked
/// (the shape <c>WireCommandAuthorityPolicy</c> uses for wire kinds).
/// </para>
///
/// <para>
/// The answer today is <see cref="Audience.Members"/> for every rule, and the reason
/// is the member's own Admin page: its read-only branch renders every rule
/// (<c>OnlineUiAdminDrawer</c>), so a rule's value IS read on a member's screen. Three
/// of them are read by behaviour as well — <see cref="HostRuleId.RemoteBackpackAccess"/>
/// decides the member card's backpack and take affordances (and whether the remote view
/// opens operable, view-only or not at all), <see cref="HostRuleId.AllowMemberCheatVerbs"/>
/// decides the member's own console write, and <see cref="HostRuleId.PiggybackWeightMultiplier"/>
/// is read by the member whose body is carrying someone
/// (<c>CarriagePatchBridge.GetCarriedEncumbrance</c> returns for the LOCAL body only).
/// A future rule that neither a member's screen nor a member's gesture reads is
/// declared <see cref="Audience.HostOnly"/> and stays off the wire — and off the
/// member's screen, which the read-only branch walks <see cref="MemberRows"/> for.
///
/// <para>
/// <see cref="Audience.HostOnly"/> is reserved for a rule that truly changes nothing but the host's own screen and
/// nothing about the game: a rule that shapes the GAME, or that touches other players, stays
/// <see cref="Audience.Members"/> even when only the host's client executes it, because the command surface is the
/// ceiling of what an operator can do — an op'd member sets it through <c>/gamerule</c> (the cheat gate), and the
/// announcement is what makes the value the same on both screens. The user's 2026-10-24 ruling, given when
/// `layer_complete_living_share` was first declared host-only: "玩法和他人相关的规则要支持作弊修改,只有真的只影响主机
/// 本地、不影响玩法的才例外".
/// </para>
/// </summary>
public static class HostRuleCensus
{
	/// <summary>Whether a rule's value reaches a member's client at all.</summary>
	public enum Audience
	{
		/// <summary>A member's screen, console or local gesture reads it: the value is announced.</summary>
		Members,

		/// <summary>Only the host reads it: the rule stays off the wire and off the member's screen.</summary>
		HostOnly,
	}

	/// <summary>
	/// The accepted value range of a numeric rule, as one closed interval. It is declared here
	/// because the value shape is the rule's own fact: the Admin page's slider and the console
	/// verb's refusal both read it, so neither can drift from the other.
	/// </summary>
	public readonly record struct ValueRange(float Minimum, float Maximum);

	/// <summary>
	/// One census row: the rule, its audience, its value shape (with a numeric rule's range), the
	/// console name a player types, its deliberate compatibility aliases, and the localization key
	/// its label uses. Both Admin views and
	/// the console's <c>/gamerule</c> verb read it.
	/// <see cref="ConservativeValue"/> is a named set's DECLARED FALLBACK: the value an unrecognised
	/// config text becomes, never the open level, and — for parity — the documented default (warn)
	/// rather than the strictest level (require). The plugin puts it FIRST in the config entry's
	/// acceptable-value list because BepInEx replaces a text the list does not accept with the list's
	/// first entry, and binds the parser's fallback to the same value. It is null for a rule that needs
	/// no fallback (a flag or a number), and a row that declares one must be a member of
	/// <see cref="HostRuleValueText.Choices"/> (the helper enforces it).
	/// </summary>
	public sealed record Row(
		HostRuleId Id,
		Audience Audience,
		HostRuleKind Kind,
		string Name,
		string LabelKey,
		ValueRange? Range = null,
		string? ConservativeValue = null,
		IReadOnlyList<string>? Aliases = null);

	/// <summary>Command completion order and the order within each Admin group.</summary>
	public static IReadOnlyList<Row> Rows { get; } =
	[
		new(HostRuleId.PvpEnabled, Audience.Members, HostRuleKind.Boolean, "pvpEnabled", "admin.rule_pvp", Aliases: ["pvp_enabled"]),
		new(HostRuleId.AutoContinue, Audience.Members, HostRuleKind.Boolean, "autoContinue", "admin.rule_auto_continue", Aliases: ["auto_continue"]),
		new(HostRuleId.AllowLateJoin, Audience.Members, HostRuleKind.Boolean, "allowLateJoin", "admin.rule_allow_late_join", Aliases: ["allow_late_join"]),
		new(HostRuleId.RemoteBackpackAccess, Audience.Members, HostRuleKind.Access, "remoteBackpackAccess", "admin.rule_remote_backpack_access", ConservativeValue: "deny", Aliases: ["remote_backpack_access"]),
		new(HostRuleId.AllowMemberCheatVerbs, Audience.Members, HostRuleKind.Boolean, "allowMemberCheatVerbs", "admin.rule_allow_member_cheat_verbs", Aliases: ["allow_member_cheat_verbs"]),
		new(HostRuleId.WidenRunSettings, Audience.Members, HostRuleKind.Boolean, "widenRunSettings", "admin.rule_widen_run_settings", Aliases: ["widen_run_settings"]),
		new(HostRuleId.PiggybackWeightMultiplier, Audience.Members, HostRuleKind.Number, "piggybackWeightMultiplier", "admin.rule_piggyback_weight", new ValueRange(0f, 3f), Aliases: ["piggyback_weight_multiplier"]),
		new(HostRuleId.NativeBindingParity, Audience.Members, HostRuleKind.Parity, "nativeBindingParity", "admin.rule_native_binding_parity", ConservativeValue: "warn", Aliases: ["native_binding_parity"]),
		new(HostRuleId.SaveInventory, Audience.Members, HostRuleKind.Boolean, "saveInventory", "admin.rule_save_inventory", Aliases: ["save_inventory"]),
		new(HostRuleId.ReviveFromTrader, Audience.Members, HostRuleKind.Boolean, "reviveFromTrader", "admin.rule_revive_trader", Aliases: ["revive_from_trader"]),
		new(HostRuleId.ReviveOnNextLevel, Audience.Members, HostRuleKind.Boolean, "reviveOnNextLevel", "admin.rule_revive_next_level", Aliases: ["revive_on_next_level"]),
		new(HostRuleId.Permadeath, Audience.Members, HostRuleKind.Boolean, "permadeath", "admin.rule_permadeath"),
		new(HostRuleId.RadiationLineStopsAboveTheFloor, Audience.Members, HostRuleKind.Boolean, "radiationLineStopsAboveTheFloor", "admin.rule_radiation_line_floor", Aliases: ["radiation_line_stops_above_the_floor"]),
		new(HostRuleId.LayerCompleteLivingShare, Audience.Members, HostRuleKind.Number, "layerCompleteLivingShare", "admin.rule_layer_complete_share", new ValueRange(0f, 1f), Aliases: ["layer_complete_living_share"]),
		new(HostRuleId.AllowPush, Audience.Members, HostRuleKind.Boolean, "allowPush", "admin.rule_allow_push", Aliases: ["allow_push"]),
		new(HostRuleId.AllowAlwaysCarry, Audience.Members, HostRuleKind.Boolean, "allowAlwaysCarry", "admin.rule_allow_always_carry", Aliases: ["allow_always_carry"]),
		new(HostRuleId.ManualWorldSpeedPermission, Audience.Members, HostRuleKind.ManualWorldSpeed, "manualWorldSpeedPermission", "admin.rule_manual_world_speed_permission", ConservativeValue: "disabled", Aliases: ["manual_world_speed_permission"]),
		new(HostRuleId.EnergyRecoveryRate, Audience.Members, HostRuleKind.Number, "energyRecoveryRate", "admin.rule_energy_recovery_rate", new ValueRange(0.1f, 10f), Aliases: ["energy_recovery_rate"]),
		new(HostRuleId.AllowVoluntaryWake, Audience.Members, HostRuleKind.Boolean, "allowVoluntaryWake", "admin.rule_allow_voluntary_wake", Aliases: ["allow_voluntary_wake"]),
	];

	/// <summary>The rows a MEMBER's client renders and acts on — the set the announcement carries.</summary>
	public static IReadOnlyList<Row> MemberRows { get; } = [.. Rows.Where(row => row.Audience == Audience.Members)];

	private static readonly IReadOnlyDictionary<HostRuleId, Row> ById = Rows.ToDictionary(row => row.Id);

	private static readonly IReadOnlyDictionary<string, Row> ByName = Rows
		.SelectMany(row => new[] { row.Name }.Concat(row.Aliases ?? []).Select(name => (Name: name, Row: row)))
		.ToDictionary(entry => entry.Name, entry => entry.Row, StringComparer.Ordinal);

	/// <summary>The canonical console names, sorted for completion and the one answer that lists them (an unknown rule).</summary>
	public static IReadOnlyList<string> Names { get; } = [.. Rows.Select(row => row.Name).OrderBy(name => name, StringComparer.Ordinal)];

	/// <summary>
	/// The row a player's <c>/gamerule</c> argument names, by exact ordinal match. Canonical names and
	/// the one-to-one compatibility aliases are case-sensitive. The returned row always carries the
	/// canonical spelling used by completions and answers.
	/// </summary>
	public static Row? Find(string name) => ByName.TryGetValue(name, out var row) ? row : null;

	/// <summary>
	/// The one row for <paramref name="rule"/>. Throws for a rule the census does not
	/// classify: an unclassified rule must fail loudly rather than inherit whichever
	/// audience a reader assumed.
	/// </summary>
	public static Row Of(HostRuleId rule) => ById.TryGetValue(rule, out var row)
		? row
		: throw new ArgumentOutOfRangeException(nameof(rule), rule, "host rule has no census row");
}
