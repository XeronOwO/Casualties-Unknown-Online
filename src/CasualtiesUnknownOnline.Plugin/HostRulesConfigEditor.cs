using System;
using System.Globalization;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;

namespace CasualtiesUnknownOnline;

/// <summary>
/// Writes the host-rule/respawn config entries from the Online UI's Admin page and the console's
/// <c>/gamerule</c> verb. The runtime exposes only the read-only <c>IHostRules</c> surface; this
/// plugin-side editor owns the concrete BepInEx <see cref="ConfigEntry{T}"/> references so both
/// writers change the same entries and persist them immediately (decision 263's change edge then
/// announces the new set).
/// </summary>
internal sealed class HostRulesConfigEditor : IHostRulesEditor
{
	private readonly ConfigFile _config;
	private readonly ConfigEntry<bool> _allowLateJoin;
	private readonly ConfigEntry<string> _remoteBackpackAccess;
	private readonly ConfigEntry<bool> _allowMemberCheatVerbs;
	private readonly ConfigEntry<bool> _widenRunSettings;
	private readonly ConfigEntry<double> _piggybackWeight;
	private readonly ConfigEntry<string> _nativeBindingParity;
	private readonly ConfigEntry<bool> _permadeath;
	private readonly ConfigEntry<bool> _reviveFromTrader;
	private readonly ConfigEntry<bool> _reviveOnNextLevel;
	private readonly ConfigEntry<bool> _keepInventory;
	private readonly ConfigEntry<bool> _radiationLineStopsAboveTheFloor;
	private readonly ConfigEntry<double> _layerCompleteLivingShare;
	private readonly ConfigEntry<bool> _allowPush;
	private readonly ConfigEntry<bool> _allowAlwaysCarry;
	private readonly ConfigEntry<string> _manualWorldSpeedPermission;
	private readonly ConfigEntry<string> _sleepAcceleration;
	private readonly ConfigEntry<float> _energyRecoveryRate;
	private readonly ConfigEntry<bool> _allowVoluntaryWake;
	private readonly ConfigEntry<bool> _allowSleepWhileRiding;
	private readonly ConfigEntry<bool> _pvpEnabled;
	private readonly ConfigEntry<bool> _shareBlueprintUnlocks;
	private readonly ConfigEntry<bool> _allowSpectating;
	private readonly ConfigEntry<bool> _allowSpectatorFreeCamera;
	private readonly ConfigEntry<bool> _spectatorMirrorEffects;

	internal HostRulesConfigEditor(
		ConfigFile config,
		ConfigEntry<bool> allowLateJoin,
		ConfigEntry<string> remoteBackpackAccess,
		ConfigEntry<bool> allowMemberCheatVerbs,
		ConfigEntry<bool> widenRunSettings,
		ConfigEntry<double> piggybackWeight,
		ConfigEntry<string> nativeBindingParity,
		ConfigEntry<bool> permadeath,
		ConfigEntry<bool> reviveFromTrader,
		ConfigEntry<bool> reviveOnNextLevel,
		ConfigEntry<bool> keepInventory,
		ConfigEntry<bool> radiationLineStopsAboveTheFloor,
		ConfigEntry<double> layerCompleteLivingShare,
		ConfigEntry<bool> allowPush,
		ConfigEntry<bool> allowAlwaysCarry,
		ConfigEntry<string> manualWorldSpeedPermission,
		ConfigEntry<string> sleepAcceleration,
		ConfigEntry<float> energyRecoveryRate,
		ConfigEntry<bool> allowVoluntaryWake,
		ConfigEntry<bool> allowSleepWhileRiding,
		ConfigEntry<bool> pvpEnabled,
		ConfigEntry<bool> shareBlueprintUnlocks,
		ConfigEntry<bool> allowSpectating,
		ConfigEntry<bool> allowSpectatorFreeCamera,
		ConfigEntry<bool> spectatorMirrorEffects)
	{
		_config = config;
		_allowLateJoin = allowLateJoin;
		_remoteBackpackAccess = remoteBackpackAccess;
		_allowMemberCheatVerbs = allowMemberCheatVerbs;
		_widenRunSettings = widenRunSettings;
		_piggybackWeight = piggybackWeight;
		_nativeBindingParity = nativeBindingParity;
		_permadeath = permadeath;
		_reviveFromTrader = reviveFromTrader;
		_reviveOnNextLevel = reviveOnNextLevel;
		_keepInventory = keepInventory;
		_radiationLineStopsAboveTheFloor = radiationLineStopsAboveTheFloor;
		_layerCompleteLivingShare = layerCompleteLivingShare;
		_allowPush = allowPush;
		_allowAlwaysCarry = allowAlwaysCarry;
		_manualWorldSpeedPermission = manualWorldSpeedPermission;
		_sleepAcceleration = sleepAcceleration;
		_energyRecoveryRate = energyRecoveryRate;
		_allowVoluntaryWake = allowVoluntaryWake;
		_allowSleepWhileRiding = allowSleepWhileRiding;
		_pvpEnabled = pvpEnabled;
		_shareBlueprintUnlocks = shareBlueprintUnlocks;
		_allowSpectating = allowSpectating;
		_allowSpectatorFreeCamera = allowSpectatorFreeCamera;
		_spectatorMirrorEffects = spectatorMirrorEffects;
	}

	/// <summary>
	/// The shared Admin and console writer, keyed by the rule the census classifies. The value is re-read with the
	/// Runtime's own value grammar before anything is written: this seam is public to the composition,
	/// so it must not trust its caller, and the check is what makes "the canonical text" a property of
	/// the write rather than a convention. A rule added to <see cref="HostRuleId"/> needs its entry in
	/// the switch below; the default arm names the rule rather than writing a neighbouring entry.
	/// </summary>
	public bool TrySet(HostRuleId rule, string value, out string? error)
	{
		var row = HostRuleCensus.Of(rule);
		if (!HostRuleValueText.TryParse(row, value, out var canonical, out error))
		{
			return false;
		}

		if (!string.Equals(canonical, value, StringComparison.Ordinal))
		{
			error = $"'{value}' is not the canonical form of {row.Name}.";
			return false;
		}

		Action write = rule switch
		{
			HostRuleId.AllowLateJoin => () => Set(_allowLateJoin, bool.Parse(value)),
			HostRuleId.RemoteBackpackAccess => () => Set(_remoteBackpackAccess, value),
			HostRuleId.AllowMemberCheatVerbs => () => Set(_allowMemberCheatVerbs, bool.Parse(value)),
			HostRuleId.WidenRunSettings => () => Set(_widenRunSettings, bool.Parse(value)),
			HostRuleId.PiggybackWeightMultiplier => () => Set(_piggybackWeight, double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture)),
			HostRuleId.NativeBindingParity => () => Set(_nativeBindingParity, value),
			HostRuleId.SaveInventory => () => Set(_keepInventory, bool.Parse(value)),
			HostRuleId.ReviveFromTrader => () => Set(_reviveFromTrader, bool.Parse(value)),
			HostRuleId.ReviveOnNextLevel => () => Set(_reviveOnNextLevel, bool.Parse(value)),
			HostRuleId.Permadeath => () => Set(_permadeath, bool.Parse(value)),
			HostRuleId.RadiationLineStopsAboveTheFloor => () => Set(_radiationLineStopsAboveTheFloor, bool.Parse(value)),
			HostRuleId.LayerCompleteLivingShare => () => Set(_layerCompleteLivingShare, double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture)),
			HostRuleId.AllowPush => () => Set(_allowPush, bool.Parse(value)),
			HostRuleId.AllowAlwaysCarry => () => Set(_allowAlwaysCarry, bool.Parse(value)),
			HostRuleId.ManualWorldSpeedPermission => () => Set(_manualWorldSpeedPermission, value),
			HostRuleId.SleepAcceleration => () => Set(_sleepAcceleration, value),
			HostRuleId.EnergyRecoveryRate => () => Set(_energyRecoveryRate, float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture)),
			HostRuleId.AllowVoluntaryWake => () => Set(_allowVoluntaryWake, bool.Parse(value)),
			HostRuleId.AllowSleepWhileRiding => () => Set(_allowSleepWhileRiding, bool.Parse(value)),
			HostRuleId.PvpEnabled => () => Set(_pvpEnabled, bool.Parse(value)),
			HostRuleId.ShareBlueprintUnlocks => () => Set(_shareBlueprintUnlocks, bool.Parse(value)),
			HostRuleId.AllowSpectating => () => Set(_allowSpectating, bool.Parse(value)),
			HostRuleId.AllowSpectatorFreeCamera => () => Set(_allowSpectatorFreeCamera, bool.Parse(value)),
			HostRuleId.SpectatorMirrorEffects => () => Set(_spectatorMirrorEffects, bool.Parse(value)),
			_ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "host rule has no config entry"),
		};

		write();
		error = null;
		return true;
	}

	private bool _writingTemplate;

	internal bool TryApplyTemplate(ConfigurationProfileStore profiles, string name,
		ConfigurationProfilePreview preview, HostRuleSet current, out ConfigurationProfileStore.Result error)
	{
		// Each setting still raises its normal change event. The announcer coalesces
		// those events on the next update, after the complete set has been written.
		var saveOnChange = _config.SaveOnConfigSet;
		_config.SaveOnConfigSet = false;
		_writingTemplate = true;
		try
		{
			return profiles.TryApply(name, preview, current, this, _config.Save, out error);
		}
		finally
		{
			_writingTemplate = false;
			_config.SaveOnConfigSet = saveOnChange;
		}
	}

	private void Set<T>(ConfigEntry<T> entry, T value)
	{
		entry.Value = value;
		if (!_writingTemplate && !_config.SaveOnConfigSet)
		{
			_config.Save();
		}
	}
}
