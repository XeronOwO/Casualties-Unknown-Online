using System;
using System.IO;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.GameAdapter;
using AdapterType = CasualtiesUnknownOnline.GameAdapter.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Diagnostics;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MelLogLevel = Microsoft.Extensions.Logging.LogLevel;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The BepInEx config → DI bridge that is owned by the plugin but not by the
/// BepInEx lifecycle class. Keeping it out of <c>Plugin.cs</c> makes the
/// plugin itself a thin BepInEx lifecycle/hotkey shell and leaves the
/// multi-section config registration in one real top-level responsibility.
/// </summary>
internal static class PluginDependencyRegistrar
{
	internal static void Apply(ConfigFile config, IServiceCollection services)
	{
		// BepInEx ConfigFile → IOptionsMonitor bridge: the plugin owns
		// the ConfigEntry declarations, the Runtime owns the options
		// snapshots and the hot-reload monitor. BepInEx clamps a file
		// value before it is read: an out-of-range number becomes the
		// bound, an unacceptable text becomes the list's first entry
		// (a log level outside the list therefore becomes Information).
		// The parsers below are the defence for a value that did not
		// come through the entry.
		var stateStreamHz = config.Bind("Sync", "StateStreamHz",
			StateStreamOptions.DefaultStateStreamHz,
			new ConfigDescription(
				"Local outgoing real-time state ceiling in Hz. Higher rates cost more bandwidth. Each recipient adapts separately.",
				new AcceptableValueRange<int>(StateStreamOptions.MinStateStreamHz, StateStreamOptions.MaxStateStreamHz)));
		var minimumLevel = config.Bind("Logging", "MinimumLevel", "Information",
			new ConfigDescription(
				"Minimum CUO log level written to BepInEx and latest.log. Information keeps normal play quiet; Debug enables high-frequency per-frame/per-event traces (clone inventory, character relay, block/sound events).",
				new AcceptableValueList<string>(["Information", "Trace", "Debug", "Warning", "Error", "Critical", "None"])));
		// Host-authoritative revive/respawn rules (KrokMP-inspired
		// co-op lifecycle). These are read at decision time, so a
		// config edit hot-reloads without a restart.
		var permadeath = config.Bind("Respawn", "Permadeath", false,
			new ConfigDescription("True = death is terminal: no trader revive and no next-level auto-respawn."));
		var reviveFromTrader = config.Bind("Respawn", "ReviveFromTrader", true,
			new ConfigDescription("True = a living player can revive a dead teammate at a friendly trader."));
		var reviveOnNextLevel = config.Bind("Respawn", "ReviveOnNextLevel", true,
			new ConfigDescription("True = dead players are auto-respawned when the host finishes the next world layer."));
		var keepInventory = config.Bind("Respawn", "KeepInventory", true,
			new ConfigDescription("True = auto-respawn keeps the character's carried/worn items."));
		var keepSkills = config.Bind("Respawn", "KeepSkills", true,
			new ConfigDescription("True = auto-respawn keeps skills/experience; false resets them."));
		services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<StateStreamOptions>>(
			new BepInExOptionsMonitor<StateStreamOptions>(
				config,
				() => new StateStreamOptions { StateStreamHz = stateStreamHz.Value },
				stateStreamHz.Definition)));
		services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LoggingOptions>>(
			new BepInExOptionsMonitor<LoggingOptions>(
				config,
				() => new LoggingOptions { MinimumLevel = ParseLogLevel(minimumLevel.Value) },
				minimumLevel.Definition)));
		services.AddSingleton(new LoggingConfigEditor(config, minimumLevel));
		services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<RespawnOptions>>(
			new BepInExOptionsMonitor<RespawnOptions>(
				config,
				() => new RespawnOptions
				{
					Permadeath = permadeath.Value,
					ReviveFromTrader = reviveFromTrader.Value,
					ReviveOnNextLevel = reviveOnNextLevel.Value,
					RespawnKeepInventory = keepInventory.Value,
					RespawnKeepSkills = keepSkills.Value,
				},
				permadeath.Definition, reviveFromTrader.Definition, reviveOnNextLevel.Definition,
				keepInventory.Definition, keepSkills.Definition)));
		// Minimal host-rules service: the new high-value flags that are
		// not already in [Respawn]. Read at decision time so a config edit
		// hot-reloads without a restart.
		var allowLateJoin = config.Bind("HostRules", "AllowLateJoin", true,
			new ConfigDescription("True = a brand-new player may join the host's already-running world."));
		// The closed sets and the numeric range are bound from the census row the console's /gamerule
		// verb reads, so a canonical write from the console cannot be clamped and the accepted sets
		// cannot drift from the verb. The ORDER is the clamp's, not the console's: BepInEx replaces a
		// config text the acceptable list does not accept with the list's FIRST entry, so
		// ChoicesForClamp puts the census's declared fallback first (deny / warn) — an unrecognised value
		// lands there, never on the open allow, and the console's own order stays allow-first. The verb
		// answers the value the entry holds AFTER the write, so a second declaration here would surface as
		// a clamp in that answer — the binding is what makes the clamp impossible in the first place.
		var remoteBackpackRow = HostRuleCensus.Of(HostRuleId.RemoteBackpackAccess);
		var nativeBindingRow = HostRuleCensus.Of(HostRuleId.NativeBindingParity);
		var manualWorldSpeedRow = HostRuleCensus.Of(HostRuleId.ManualWorldSpeedPermission);
		var sleepAccelerationRow = HostRuleCensus.Of(HostRuleId.SleepAcceleration);
		var recoveryRange = HostRuleCensus.Of(HostRuleId.EnergyRecoveryRate).Range!.Value;
		var weightRow = HostRuleCensus.Of(HostRuleId.PiggybackWeightMultiplier);
		var remoteBackpackAccess = config.Bind("HostRules", "RemoteBackpackAccess", "allow",
			new ConfigDescription(
				"Host-only: who may open and operate another player's backpack. allow = anyone (today's cooperative rule); unconscious_or_dead = a conscious owner's pack opens view-only and only an unconscious or dead body may be operated on; deny = nobody. Enforced on the host; a member's client reads the announced value.",
				new AcceptableValueList<string>([.. HostRuleValueText.ChoicesForClamp(remoteBackpackRow)])));
		var allowMemberCheatVerbs = config.Bind("HostRules", "AllowMemberCheatVerbs", false,
			new ConfigDescription("Host-only: the cheat switch — true = members may run the cheat verbs (/data's write verbs, /give, /summon, /heal, /gamerule) at all. It is one of TWO rulings: the member must ALSO be on this host's cheat roster (granted with /op). False (default) = every member's cheat verb is refused by name, the reason is named back, and the member's client puts back the value it had already applied. The host's own verbs ignore both: its standing is the online switch."));
		var widenRunSettings = config.Bind("HostRules", "WidenRunSettings", true,
			new ConfigDescription("Host-only: widen the native custom run-settings sliders in co-op so the run can be tuned for the actual lobby size. Values still ride the existing world-start params."));
		var piggybackWeight = config.Bind("HostRules", "PiggybackWeightMultiplier", 0.8,
			new ConfigDescription(
				"Host-only: fraction of a carried/rider player's full encumbrance added to the carrier while a carry/piggyback relation is active. 0 disables the movement penalty.",
				new AcceptableValueRange<double>(weightRow.Range!.Value.Minimum, weightRow.Range.Value.Maximum)));
		var nativeBindingParity = config.Bind("HostRules", "NativeBindingParity", "warn",
			new ConfigDescription(
				"When a player joins, compare the game functions each shared mod declares. If they differ, allow lets the player join, warn also logs the difference on the host (default), and require blocks the join.",
				new AcceptableValueList<string>([.. HostRuleValueText.ChoicesForClamp(nativeBindingRow)])));
		var radiationLineStopsAboveTheFloor = config.Bind("HostRules", "RadiationLineStopsAboveTheFloor", true,
			new ConfigDescription("True = the radiation line stops a margin above the layer floor instead of descending past it, so the bottom of a layer stays livable and a group can share supplies and rest. False = the game's own uncapped descent."));
		var layerCompleteLivingShare = config.Bind("HostRules", "LayerCompleteLivingShare", 1.0,
			new ConfigDescription(
				"Host-only: the share of LIVING players that must have finished the current layer before the host's end-of-layer panel shows its two choices. 1 = every living player; the host's own body's state does not matter, so a dead host still gets the panel once the share is met.",
				new AcceptableValueRange<double>(0.0, 1.0)));
		var allowPush = config.Bind("HostRules", "AllowPush", true,
			new ConfigDescription("Host-only: the cross-player push/shove is open. Off refuses the gesture on the pusher's own client with a named reason and refuses it again on the host; the target never moves. On by default, which is the co-op behaviour the mod has always had."));
		var allowAlwaysCarry = config.Bind("HostRules", "AllowAlwaysCarry", false,
			new ConfigDescription("Allow a rescue carry of a conscious teammate. The carrier must always be alive and conscious. Riding on a teammate’s back has separate rules."));
		var manualWorldSpeedPermission = config.Bind("HostRules", "ManualWorldSpeedPermission", "disabled",
			new ConfigDescription("Host-only: who may manually change the shared world speed. disabled (default) = nobody; host_only = host only; anyone = host and members. Automatic sleep acceleration and restoration are not governed by this setting.",
				new AcceptableValueList<string>([.. HostRuleValueText.ChoicesForClamp(manualWorldSpeedRow)])));
		var sleepAcceleration = config.Bind("HostRules", "SleepAcceleration", SleepAccelerationText.Format(SleepAccelerationMode.Unconscious),
			new ConfigDescription("Automatic time acceleration for living players. unconscious includes both sleep and knockouts. sleeping requires everyone to be asleep. never disables automatic acceleration.",
				new AcceptableValueList<string>([.. HostRuleValueText.ChoicesForClamp(sleepAccelerationRow)])));
		var energyRecoveryRate = config.Bind("HostRules", "EnergyRecoveryRate", 1f,
			new ConfigDescription("Scale energy recovery during sleep or unconsciousness. During sleep the same multiplier applies to the extra recovery from low mood up to neutral.",
				new AcceptableValueRange<float>(recoveryRange.Minimum, recoveryRange.Maximum)));
		var allowVoluntaryWake = config.Bind("HostRules", "AllowVoluntaryWake", false,
			new ConfigDescription("Allow ending a voluntary nap early. Medication and forced sleep still follow native rules."));
		var pvpEnabled = config.Bind("HostRules", "PvpEnabled", false,
			"Allow direct attacks on other players, including arrows. World hazards and self-injury have separate rules.");
		var shareBlueprintUnlocks = config.Bind("HostRules", "ShareBlueprintUnlocks", true,
			"Teach future blueprint recipes to everyone in this run, including later arrivals. Existing unlocks are unchanged.");
		var allowSleepWhileRiding = config.Bind("HostRules", "AllowSleepWhileRiding", false,
			new ConfigDescription("Allow riders to start a nap on a teammate. Forced sleep and early waking follow their own rules."));
		var allowSpectating = config.Bind("HostRules", "AllowSpectating", true,
			new ConfigDescription("Allow players to follow teammates while dead, unconscious, asleep or out of play."));
		var allowSpectatorFreeCamera = config.Bind("HostRules", "AllowSpectatorFreeCamera", false,
			new ConfigDescription("Allow spectators to leave the follow camera and explore independently."));
		var spectatorMirrorEffects = config.Bind("HostRules", "SpectatorMirrorEffects", true,
			new ConfigDescription("Show screen effects and play critical sounds from the followed teammate. Free camera always disables both."));
		services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(
			new BepInExOptionsMonitor<HostRulesOptions>(
				config,
				() => new HostRulesOptions
				{
					AllowLateJoin = allowLateJoin.Value,
					RemoteBackpackAccess = ParseRemoteBackpackAccess(remoteBackpackAccess.Value, remoteBackpackRow),
					AllowMemberCheatVerbs = allowMemberCheatVerbs.Value,
					RadiationLineStopsAboveTheFloor = radiationLineStopsAboveTheFloor.Value,
					LayerCompleteLivingShare = (float)layerCompleteLivingShare.Value,
					WidenRunSettings = widenRunSettings.Value,
					PiggybackWeightMultiplier = (float)piggybackWeight.Value,
					NativeBindingParity = ParseNativeBindingParity(nativeBindingParity.Value, nativeBindingRow),
					AllowPush = allowPush.Value,
					AllowAlwaysCarry = allowAlwaysCarry.Value,
					ManualWorldSpeedPermission = ParseManualWorldSpeedAccess(manualWorldSpeedPermission.Value, manualWorldSpeedRow),
					SleepAcceleration = SleepAccelerationText.TryParse(sleepAcceleration.Value, out var mode) ? mode : SleepAccelerationMode.Never,
					EnergyRecoveryRate = float.IsNaN(energyRecoveryRate.Value) ? 1f : energyRecoveryRate.Value,
					AllowVoluntaryWake = allowVoluntaryWake.Value,
					AllowSleepWhileRiding = allowSleepWhileRiding.Value,
					ShareBlueprintUnlocks = shareBlueprintUnlocks.Value,
					PvpEnabled = pvpEnabled.Value,
					AllowSpectating = allowSpectating.Value,
					AllowSpectatorFreeCamera = allowSpectatorFreeCamera.Value,
					SpectatorMirrorEffects = spectatorMirrorEffects.Value,
				},
				allowLateJoin.Definition,
				remoteBackpackAccess.Definition,
				allowMemberCheatVerbs.Definition,
				widenRunSettings.Definition, piggybackWeight.Definition,
				radiationLineStopsAboveTheFloor.Definition,
				layerCompleteLivingShare.Definition,
				allowPush.Definition,
				allowAlwaysCarry.Definition,
				manualWorldSpeedPermission.Definition,
				sleepAcceleration.Definition,
				energyRecoveryRate.Definition,
				allowVoluntaryWake.Definition,
				allowSleepWhileRiding.Definition,
				shareBlueprintUnlocks.Definition,
				pvpEnabled.Definition,
				allowSpectating.Definition,
				allowSpectatorFreeCamera.Definition,
				spectatorMirrorEffects.Definition,
				nativeBindingParity.Definition)));

		// World archive policy (S4.4, decision 25): the interval autosave and the backup
		// retention. The runtime reads the monitor at each decision, so a config edit
		// hot-reloads without a restart. BepInEx's range validation clamps a file value
		// to the bound as well, so SaveOptions' own clamp is a second line of defence:
		// neither "autosave every 0 minutes" nor "keep 0 archives" is a policy this
		// system may execute, and a caller that builds SaveOptions directly never passes
		// through the entry.
		var autosaveEnabled = config.Bind("Save", "AutosaveEnabled", true,
			new ConfigDescription(
				"Host-only: write an interval autosave while a world is being played. Off leaves the player's /save, the layer-end cut and the menu-return cut in place."));
		var autosaveIntervalMinutes = config.Bind("Save", "AutosaveIntervalMinutes", SaveOptions.DefaultAutosaveIntervalMinutes,
			new ConfigDescription(
				"Host-only: minutes between two interval autosaves (the auto-*.cuoz archives). The interval restarts whenever a cut reaches the writer: a committed cut of any trigger, or an attempt the writer refused.",
				new AcceptableValueRange<int>(SaveOptions.MinAutosaveIntervalMinutes, SaveOptions.MaxAutosaveIntervalMinutes)));
		var backupRetentionCount = config.Bind("Save", "BackupRetentionCount", SaveOptions.DefaultBackupRetentionCount,
			new ConfigDescription(
				"Host-only: how many backup archives one world keeps. The oldest are pruned after each committed cut; the newest archive is never pruned.",
				new AcceptableValueRange<int>(SaveOptions.MinBackupRetentionCount, SaveOptions.MaxBackupRetentionCount)));
		services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<SaveOptions>>(
			new BepInExOptionsMonitor<SaveOptions>(
				config,
				() => new SaveOptions
				{
					AutosaveEnabled = autosaveEnabled.Value,
					AutosaveIntervalMinutes = autosaveIntervalMinutes.Value,
					BackupRetentionCount = backupRetentionCount.Value,
				},
				autosaveEnabled.Definition, autosaveIntervalMinutes.Definition, backupRetentionCount.Definition)));

		// The ceiling the window edits is this entry, read back after the write so the page never
		// shows a number the file does not hold.
		services.Replace(ServiceDescriptor.Singleton<IBackupRetentionWriter>(
			new SaveConfigRetentionWriter(backupRetentionCount)));

		// UI language: en or zh. The localization service normalizes anything
		// starting with "zh" to zh and everything else to English.
		var language = config.Bind("UI", "Language", "en",
			new ConfigDescription(
				"CUO UI language. Supported: en, zh.",
				new AcceptableValueList<string>(["en", "zh"])));
		services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LocalizationOptions>>(
			new BepInExOptionsMonitor<LocalizationOptions>(
				config,
				() => new LocalizationOptions { Language = language.Value },
				language.Definition)));
		services.AddSingleton(new LocalizationConfigEditor(config, language));

		services.AddSingleton(new WorldPalettePreference(config.Bind(
			"UI", "WorldPalette", WorldPalette.Original,
			"Local game view colour scheme. Original disables filtering. Violet shifts reds toward violet, Teal shifts greens toward cyan.")));

		// Local player marker colour: empty = the automatic per-SteamId palette, otherwise the colour's
		// own hex text (#RRGGBB, or #RRGGBBAA for a translucent marker) — an arbitrary colour is not an
		// index. This local preference travels through the handshake and roster.
		var playerColor = config.Bind("UI", "PlayerColor", "",
			new ConfigDescription(
				"Player marker colour. Empty = an automatic per-SteamId palette colour; #RRGGBB = a chosen colour, or #RRGGBBAA to make the marker translucent."));
		services.AddSingleton(new PlayerColorConfigEditor(config, playerColor));

		// Host-rule write path for the Online UI's Admin page and the console's /gamerule verb. The
		// runtime reads through IOptionsMonitor; this editor holds the ConfigEntry references so both
		// writers persist the same entries.
		services.AddSingleton(new HostRulesConfigEditor(
			config: config,
			allowLateJoin: allowLateJoin,
			remoteBackpackAccess: remoteBackpackAccess,
			allowMemberCheatVerbs: allowMemberCheatVerbs,
			widenRunSettings: widenRunSettings,
			piggybackWeight: piggybackWeight,
			nativeBindingParity: nativeBindingParity,
			permadeath: permadeath,
			reviveFromTrader: reviveFromTrader,
			reviveOnNextLevel: reviveOnNextLevel,
			keepInventory: keepInventory,
			radiationLineStopsAboveTheFloor: radiationLineStopsAboveTheFloor,
			layerCompleteLivingShare: layerCompleteLivingShare,
			allowPush: allowPush,
			allowAlwaysCarry: allowAlwaysCarry,
			manualWorldSpeedPermission: manualWorldSpeedPermission,
			sleepAcceleration: sleepAcceleration,
			energyRecoveryRate: energyRecoveryRate,
			allowVoluntaryWake: allowVoluntaryWake,
			allowSleepWhileRiding: allowSleepWhileRiding,
			pvpEnabled: pvpEnabled,
			shareBlueprintUnlocks: shareBlueprintUnlocks,
			allowSpectating: allowSpectating,
			allowSpectatorFreeCamera: allowSpectatorFreeCamera,
			spectatorMirrorEffects: spectatorMirrorEffects));
		// The console's /gamerule verb writes through this editor; the Runtime default is a disabled
		// no-op so the Runtime-only composition still resolves the same interface.
		services.Replace(ServiceDescriptor.Singleton<IHostRulesEditor>(
			p => p.GetRequiredService<HostRulesConfigEditor>()));

		// IP-direct (non-Steam) connection settings. The custom display name is
		// used only in IP-direct sessions; Steam sessions keep using the Steam
		// persona name. Ports are validated by BepInEx's range.
		var ipListenPort = config.Bind("IpDirect", "ListenPort", 7777,
			new ConfigDescription(
				"TCP port the IP-direct host listens on.",
				new AcceptableValueRange<int>(1, 65535)));
		var ipJoinAddress = config.Bind("IpDirect", "JoinAddress", "127.0.0.1",
			new ConfigDescription("IP address or hostname of an IP-direct host to join."));
		var ipJoinPort = config.Bind("IpDirect", "JoinPort", 7777,
			new ConfigDescription(
				"TCP port of an IP-direct host to join.",
				new AcceptableValueRange<int>(1, 65535)));
		var ipDisplayName = config.Bind("IpDirect", "DisplayName", "",
			new ConfigDescription("Custom in-game display name for IP-direct sessions (empty = player-<id>). Names may be shared."));
		services.AddSingleton(new IpDirectConfigEditor(
			config,
			ipListenPort,
			ipJoinAddress,
			ipJoinPort,
			ipDisplayName));

		// Opt-in hot-path latency instrumentation. Default off: it must not
		// affect normal play; when enabled it only adds a stopwatch per
		// measured domain call and a one-line-per-name summary at the log
		// interval.
		var latencyEnabled = config.Bind("Diagnostics", "LatencyInstrumentation", false,
			new ConfigDescription("True = collect and log per-domain CUO update-pump timing (opt-in, off by default)."));
		var latencyInterval = config.Bind("Diagnostics", "LatencyLogIntervalSeconds", 1.0,
			new ConfigDescription(
				"Seconds between aggregated hot-path latency log lines.",
				new AcceptableValueRange<double>(0.1, 60.0)));
		var latencySlowFrameThreshold = config.Bind("Diagnostics", "SlowFrameThresholdMs", 25.0,
			new ConfigDescription(
				"Whole-frame latency above this many milliseconds is counted as a slow/frame-drop sample.",
				new AcceptableValueRange<double>(0.0, 1000.0)));
		services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LatencyOptions>>(
			new BepInExOptionsMonitor<LatencyOptions>(
				config,
				() => new LatencyOptions
				{
					Enabled = latencyEnabled.Value,
					LogIntervalSeconds = Math.Max(0.1, latencyInterval.Value),
					SlowFrameThresholdMs = Math.Max(0.0, latencySlowFrameThreshold.Value),
				},
				latencyEnabled.Definition, latencyInterval.Definition, latencySlowFrameThreshold.Definition)));
		services.AddSingleton<LatencyInstrumentation>();
		services.AddSingleton(p => new ProfileSettings(config, p.GetRequiredService<ILocalizationService>(),
			p.GetRequiredService<ProfileStackWindow>()));

		// The Game Adapter — its singleton, its capability ports and every service it
		// owns — registers through its own composition (review/plugin-host-shell.md),
		// so this pass owns the BepInEx config bridge and the plugin-side editors and
		// never names an adapter type.
		GameAdapterComposition.Register(services);

		// Stage 3: an optional capability can be left out as a whole unit; an unknown
		// or Required id is refused by the installer and installs anyway.
		var disabledCapabilities = config.Bind(
			"Adapter",
			"DisabledCapabilities",
			string.Empty,
			"Comma-separated optional capability ids to leave out at install (empty = all installed).");
		var disabledIds = disabledCapabilities.Value.Split([','], StringSplitOptions.RemoveEmptyEntries);
		for (var i = 0; i < disabledIds.Length; i++)
		{
			disabledIds[i] = disabledIds[i].Trim();
		}

		AdapterType.DisabledCapabilities = disabledIds;

		// Each client keeps its own rule templates beside its configuration.
		var configDirectory = Path.GetDirectoryName(config.ConfigFilePath);
		if (string.IsNullOrEmpty(configDirectory))
		{
			configDirectory = Directory.GetCurrentDirectory();
		}

		var profileDirectory = Path.Combine(configDirectory, "CasualtiesUnknownOnline.Profiles");
		services.AddSingleton(p => new ConsoleHistoryFile(
			Path.Combine(configDirectory, "CasualtiesUnknownOnline.command-history.txt"),
			p.GetRequiredService<ILogger<ConsoleHistoryFile>>()));
		services.AddSingleton(p => new ConfigurationProfileStore(
			profileDirectory,
			p.GetRequiredService<ILogger<ConfigurationProfileStore>>(), p.GetRequiredService<ModConfigurationStore>()));

		// Persist newly bound configuration entries (e.g. a fresh [UI] Language
		// section on an existing install) so users can see and edit them.
		config.Save();
	}

	private static MelLogLevel ParseLogLevel(string text) =>
		Enum.TryParse(text, ignoreCase: true, out MelLogLevel level)
		&& Enum.IsDefined(typeof(MelLogLevel), level)
			? level
			: MelLogLevel.Information;

	/// <summary>A config file value outside the entry's AcceptableValueList is clamped by BepInEx to the
	/// list's FIRST entry, which <see cref="HostRuleValueText.ChoicesForClamp"/> puts at the rule's
	/// declared fallback (warn). The parser's own fallback is not declared here: it is the same census
	/// value, parsed through the same text form, so the list's order and this path cannot disagree. A
	/// rule whose census fallback does not parse is a census defect and throws during composition.</summary>
	private static NativeBindingParity ParseNativeBindingParity(string text, HostRuleCensus.Row row)
	{
		if (NativeBindingParityText.TryParse(text, out var parity))
		{
			return parity;
		}

		return NativeBindingParityText.TryParse(row.ConservativeValue, out var fallback)
			? fallback
			: throw new InvalidOperationException($"host rule '{row.Name}' has no parseable fallback value");
	}

	/// <summary>A config file value outside the entry's AcceptableValueList is clamped by BepInEx to the
	/// list's FIRST entry, which <see cref="HostRuleValueText.ChoicesForClamp"/> puts at the rule's
	/// declared fallback (deny); the entry's own documented default stays allow. The parser's fallback is
	/// the same census value parsed through the same text form, so the two cannot disagree.</summary>
	private static RemoteBackpackAccess ParseRemoteBackpackAccess(string text, HostRuleCensus.Row row)
	{
		if (RemoteBackpackAccessText.TryParse(text, out var access))
		{
			return access;
		}

		return RemoteBackpackAccessText.TryParse(row.ConservativeValue, out var fallback)
			? fallback
			: throw new InvalidOperationException($"host rule '{row.Name}' has no parseable fallback value");
	}

	private static ManualWorldSpeedAccess ParseManualWorldSpeedAccess(string text, HostRuleCensus.Row row)
	{
		if (ManualWorldSpeedAccessText.TryParse(text, out var access))
		{
			return access;
		}

		return ManualWorldSpeedAccessText.TryParse(row.ConservativeValue, out var fallback)
			? fallback
			: throw new InvalidOperationException($"host rule '{row.Name}' has no parseable fallback value");
	}
}




