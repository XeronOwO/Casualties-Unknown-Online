namespace CasualtiesUnknownOnline.Runtime.Session.HostRules;

/// <summary>
/// One host rule, named exactly as <see cref="IHostRules"/> names it. It is the key
/// the census, the announcement and every local check share: a rule is addressed by
/// this id rather than by one of its readers, so "which rules does a member's client
/// act on" is answered once
/// (<see cref="HostRuleCensus"/>) instead of once per call site.
///
/// <para>
/// The enum's names are the rule's own identity. The console's spelling (lowercase snake case) is
/// declared per rule in <see cref="HostRuleCensus"/>, and a refusal names that spelling, so the
/// operator learns the word the verb actually accepts.
/// </para>
/// </summary>
public enum HostRuleId
{
	AllowLateJoin,
	RemoteBackpackAccess,
	AllowMemberCheatVerbs,
	WidenRunSettings,
	PiggybackWeightMultiplier,
	NativeBindingParity,
	SaveInventory,
	ReviveFromTrader,
	ReviveOnNextLevel,
	Permadeath,

	/// <summary>The radiation line stops a margin above the layer floor instead of descending past it (the host rule the user asked to align with).</summary>
	RadiationLineStopsAboveTheFloor,

	/// <summary>
	/// The end-of-layer panel's two choices appear on the HOST's screen only when this share of the LIVING players
	/// has finished the layer (0..1). A member's Admin page renders it and an op'd member may set it through
	/// `/gamerule`, so the value is announced like every other rule.
	/// </summary>
	LayerCompleteLivingShare,

	/// <summary>
	/// The cross-player push/shove is open. Off means no push is formed or accepted at all; the operator's own
	/// client refuses first (so a refused gesture never reads as one that silently did nothing) and the host
	/// judges the rule again on the request, because a member's client is never the gate (decision 263's shape).
	/// </summary>
	AllowPush,

	/// <summary>
	/// Carrying ignores the game's own state preconditions: an unconscious/dead carrier may carry, and a
	/// conscious-alive body may be carried in the classic carry (the piggyback mode keeps its own rider rule).
	/// Off by default, because the game's rules are the co-op default.
	/// </summary>
	AllowAlwaysCarry,

	/// <summary>Who may manually change the shared world speed; automatic sleep acceleration is separate.</summary>
	ManualWorldSpeedPermission,

	/// <summary>Scales energy regeneration during sleep or unconsciousness and low mood recovery from sleep.</summary>
	EnergyRecoveryRate,

	/// <summary>Allow a player to end their own voluntary nap early.</summary>
	AllowVoluntaryWake,

	/// <summary>Allow riders to start a voluntary nap on a teammate.</summary>
	AllowSleepWhileRiding,

	/// <summary>Allow players to follow teammates while dead, unconscious, asleep or out of play.</summary>
	AllowSpectating,

	/// <summary>Allow spectators to leave the follow camera and explore independently.</summary>
	AllowSpectatorFreeCamera,

	/// <summary>Show screen effects and play critical sounds from the followed teammate. Free camera always disables both.</summary>
	SpectatorMirrorEffects,

	/// <summary>Share future blueprint reads with everyone in this run.</summary>
	ShareBlueprintUnlocks,

	/// <summary>Allow direct attacks on other players.</summary>
	PvpEnabled,

	/// <summary>When all living participants may speed up the world automatically.</summary>
	SleepAcceleration,
}
