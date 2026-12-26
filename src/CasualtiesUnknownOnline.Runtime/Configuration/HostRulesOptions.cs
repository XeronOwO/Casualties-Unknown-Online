using CasualtiesUnknownOnline.Runtime.Session.HostRules;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>
/// The host-rule flags that are not already owned by <see cref="RespawnOptions"/>.
/// The host rules service composes this with <see cref="RespawnOptions"/> into
/// one read-only host-rules surface. Backed by <c>IOptionsMonitor&lt;T&gt;</c>
/// so a BepInEx config edit hot-reloads without a restart.
/// </summary>
public sealed class HostRulesOptions
{
	/// <summary>
	/// Player-vs-player damage is enabled. The PVP damage domain is intentionally
	/// not built yet (backlog §2.6); this flag is the host-rule surface reserved
	/// for that future domain and currently has no gameplay effect.
	/// </summary>
	public bool PvpEnabled { get; set; }

	/// <summary>
	/// Automatically continue to the next world layer after generation finishes
	/// instead of requiring the host to click again. Reserved host-rule surface;
	/// the auto-continue flow is not wired yet.
	/// </summary>
	public bool AutoContinue { get; set; }

	/// <summary>
	/// A brand-new player may handshake and enter the host's already-running
	/// world. Disabling it rejects new members while the host is in-world;
	/// reconnects of already-known members are always allowed.
	/// </summary>
	public bool AllowLateJoin { get; set; } = true;

	/// <summary>
	/// Host-only: who may open and operate another player's backpack
	/// (<see cref="RemoteBackpackAccess"/>). The default is <see cref="RemoteBackpackAccess.Allow"/>,
	/// which is the cooperative rule the mod has always had; the middle value keeps a
	/// conscious owner's backpack view-only and lets only an unconscious or dead body be
	/// operated on; deny closes the whole family. Enforced on the host, read by a member's
	/// client from the announced set, and named in every refusal.
	/// </summary>
	public RemoteBackpackAccess RemoteBackpackAccess { get; set; } = RemoteBackpackAccess.Allow;

	/// <summary>
	/// Host-only: widen the native custom run-settings sliders in co-op so the
	/// run can be tuned for the actual lobby size. The slider limits are UI-only;
	/// selected values still ride the existing world-start params unchanged.
	/// </summary>
	public bool WidenRunSettings { get; set; } = true;

	/// <summary>
	/// Host-only: the fraction of a carried/rider player's full encumbrance that
	/// is added to the carrier's own encumbrance while a carry/piggyback relation
	/// is active. Matches KrokMP's <c>PiggybackWeightMultiplier</c> rule spirit:
	/// 0 disables the movement penalty, 0.8 is the KrokMP default.
	/// </summary>
	public float PiggybackWeightMultiplier { get; set; } = 0.8f;

	/// <summary>
	/// Host-only: the CHEAT SWITCH of the family — whether members may run the cheat
	/// verbs at all (<c>/data</c>'s write verbs, <c>/give</c> and <c>/summon</c>). OFF
	/// by default, because the family is deliberately "not a cheating surface by
	/// default" (`done/item-and-entity-data-commands.md`).
	///
	/// <para>
	/// It is one of TWO host rulings a member's cheat verb needs, and it is the broader
	/// one: this switch says the family is open, and the cheat roster
	/// (<c>CheatPermissions</c>, edited by <c>/op</c> and <c>/deop</c>) says WHO may
	/// ask. A granted member is refused while the switch is off — the user's
	/// 2026-10-18 ruling — and the switch alone admits nobody; the host's own verbs
	/// bypass both, because its standing is the online switch.
	/// </para>
	///
	/// <para>
	/// The switch follows what a member may REPORT on at all rather than what it
	/// happens to hold: its own carried, installed or contained item, or world
	/// content — the same item set a native use may report, because a console write is
	/// that same kind of fact (see <c>KernelCommandGateway.MayReportOn</c>). It is a
	/// rule over the VERB, never a check on the value: the pre-release model still
	/// trusts a member's report of its own item's state, and questioning the state
	/// itself is S3's stage (<c>todo/validation-and-source-checks.md</c>).
	/// </para>
	///
	/// <para>
	/// It is enforced on BOTH sides: the member's own console refuses a cheat verb
	/// while the announced switch is off (no round trip, the reason where the operator
	/// typed), and the HOST's admission seam judges it again — the member's console can
	/// never be the gate. A refused request is answered by name, and the member's client
	/// puts its already-changed local value back — with this off, a member's
	/// <c>/data set</c> therefore reads the value it wrote, then reads the refusal and
	/// the restored value in the same console.
	/// </para>
	/// </summary>
	public bool AllowMemberCheatVerbs { get; set; }

	/// <summary>
	/// Host-only: how a member's declared native binding is judged when it differs
	/// from the host's own for a mod both sides list (allow / warn / require).
	/// Warn is the default on purpose: the declaration is new, so a host that
	/// refused by default would lock out every session whose host updated first.
	/// </summary>
	public NativeBindingParity NativeBindingParity { get; set; } = NativeBindingParity.Warn;

	/// <summary>
	/// Host-only: the radiation line stops a margin above the layer floor instead of
	/// descending past it, so the bottom of a layer stays livable and a group can share
	/// supplies and rest there. ON by default, which is the behaviour the user asked to
	/// align with; turning it off restores the game's own uncapped descent.
	/// </summary>
	public bool RadiationLineStopsAboveTheFloor { get; set; } = true;

	/// <summary>The share of living players that must finish the layer before the host's panel shows its choices (0..1).</summary>
	public float LayerCompleteLivingShare { get; set; } = 1f;

	/// <summary>
	/// Host-only: the cross-player push/shove is open. ON by default, which is the co-op behaviour the mod has
	/// always had. Off refuses the gesture on the operator's own client with a named reason, refuses it again on
	/// the host, and the target never moves.
	/// </summary>
	public bool AllowPush { get; set; } = true;

	/// <summary>
	/// Host-only: carrying ignores the game's own state preconditions — an unconscious or dead carrier may carry,
	/// and a conscious-alive body may be carried in the classic carry. OFF by default, so the game's own rules
	/// apply unless the host says otherwise. Enforced on the host (the relation's authority) and announced, so a
	/// member's client reads the same value.
	/// </summary>
	public bool AllowAlwaysCarry { get; set; }

	/// <summary>Who may manually change shared world speed. Disabled by default; automatic sleep acceleration is unaffected.</summary>
	public ManualWorldSpeedAccess ManualWorldSpeedPermission { get; set; } = ManualWorldSpeedAccess.Disabled;

	public float EnergyRecoveryRate { get; set; } = 1f;

	public bool AllowVoluntaryWake { get; set; }

	public bool AllowSleepWhileRiding { get; set; }

	/// <summary>Allow players to follow teammates while dead, unconscious, asleep or out of play.</summary>
	public bool AllowSpectating { get; set; } = true;

	/// <summary>Allow spectators to leave the follow camera and explore independently.</summary>
	public bool AllowSpectatorFreeCamera { get; set; }

	/// <summary>Show screen effects and play critical sounds from the followed teammate. Free camera always disables both.</summary>
	public bool SpectatorMirrorEffects { get; set; } = true;
}
