namespace CasualtiesUnknownOnline.Runtime.Session.HostRules;

/// <summary>
/// The value shape of one host rule — which of <see cref="HostRuleSet"/>'s typed
/// accessors answers it, and therefore how a reader that walks the census renders it.
/// </summary>
public enum HostRuleKind
{
	/// <summary>A flag: the rule is on or off (<see cref="HostRuleSet.Boolean"/>).</summary>
	Boolean,

	/// <summary>A scalar the rule is stored at (<see cref="HostRuleSet.Number"/>).</summary>
	Number,

	/// <summary>The three-way native-binding parity level (<see cref="HostRuleSet.Parity"/>).</summary>
	Parity,

	/// <summary>The three-way remote-backpack access level (<see cref="HostRuleSet.Access"/>).</summary>
	Access,

	/// <summary>The three-way permission for manual session-wide world-speed changes.</summary>
	ManualWorldSpeed,

	/// <summary>When sleep or unconsciousness accelerates the shared clock.</summary>
	SleepAcceleration,
}
