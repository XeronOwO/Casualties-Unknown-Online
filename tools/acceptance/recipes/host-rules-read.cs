// recipe: host-rules-read
// args: none
// serves: host-rules-replication
// returns: ok, role, sessionActive, announced, remoteBackpackAccess, allowMemberCheatVerbs,
//          piggybackWeightMultiplier, nativeBindingParity, permadeath, reviveFromTrader,
//          forbidsMemberCheatVerbs, allowPush, allowAlwaysCarry, manualWorldSpeedPermission, energyRecoveryRate, allowVoluntaryWake, allowSleepWhileRiding, error
//          forbidsMemberCheatVerbs, allowPush, allowAlwaysCarry, manualWorldSpeedPermission, energyRecoveryRate, allowVoluntaryWake, allowSpectating, error
//          forbidsMemberCheatVerbs, allowPush, allowAlwaysCarry, manualWorldSpeedPermission, energyRecoveryRate, allowVoluntaryWake, allowSpectatorFreeCamera, error
//          forbidsMemberCheatVerbs, allowPush, allowAlwaysCarry, manualWorldSpeedPermission, energyRecoveryRate, allowVoluntaryWake, spectatorMirrorEffects, error
//
// Reads the host-rule surface THIS client is acting on, so an acceptance record can cite what the client
// itself believed rather than what its log said: whether an announcement has arrived at all, the values in
// force (`HostRulesService.Current` — the host's announced set on a member, this process's own config on a
// host), and the local-check verdict the member's own console asks before it writes
// (`AnnouncedHostRules.Forbids`). One eval, read-only.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	if (services == null) { return "{\"ok\":false,\"error\":\"no-services\"}"; }
	var session = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var store = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.HostRules.AnnouncedHostRules));
	var service = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.HostRules.HostRulesService));
	if (session == null || store == null || service == null) { return "{\"ok\":false,\"error\":\"no-rule-services\"}"; }
	var control = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)session;
	var announced = (CasualtiesUnknownOnline.Runtime.Session.HostRules.AnnouncedHostRules)store;
	var inForce = ((CasualtiesUnknownOnline.Runtime.Session.HostRules.HostRulesService)service).Current;
	var builder = new System.Text.StringBuilder();
	builder.Append("{\"ok\":true")
		.Append(",\"role\":\"").Append(control.Role.ToString()).Append('"')
		.Append(",\"sessionActive\":").Append(control.SessionActive ? "true" : "false")
		.Append(",\"announced\":").Append(announced.Current.HasValue ? "true" : "false")
		.Append(",\"remoteBackpackAccess\":\"").Append(CasualtiesUnknownOnline.Runtime.Configuration.RemoteBackpackAccessText.Format(inForce.RemoteBackpackAccess)).Append('"')
		.Append(",\"allowMemberCheatVerbs\":").Append(inForce.AllowMemberCheatVerbs ? "true" : "false")
		.Append(",\"piggybackWeightMultiplier\":").Append(inForce.PiggybackWeightMultiplier.ToString(System.Globalization.CultureInfo.InvariantCulture))
		.Append(",\"nativeBindingParity\":\"").Append(inForce.NativeBindingParity.ToString()).Append('"')
		.Append(",\"permadeath\":").Append(inForce.Permadeath ? "true" : "false")
		.Append(",\"reviveFromTrader\":").Append(inForce.ReviveFromTrader ? "true" : "false")
		.Append(",\"forbidsMemberCheatVerbs\":").Append(announced.Forbids(CasualtiesUnknownOnline.Runtime.Session.HostRules.HostRuleId.AllowMemberCheatVerbs) ? "true" : "false")
		.Append(",\"allowPush\":").Append(inForce.AllowPush ? "true" : "false")
		.Append(",\"allowAlwaysCarry\":").Append(inForce.AllowAlwaysCarry ? "true" : "false")
		.Append(",\"manualWorldSpeedPermission\":\"").Append(CasualtiesUnknownOnline.Runtime.Session.HostRules.ManualWorldSpeedAccessText.Format(inForce.ManualWorldSpeedPermission)).Append('"')
		.Append(",\"energyRecoveryRate\":").Append(inForce.EnergyRecoveryRate.ToString(System.Globalization.CultureInfo.InvariantCulture))
		.Append(",\"allowVoluntaryWake\":").Append(inForce.AllowVoluntaryWake ? "true" : "false")
		.Append(",\"allowSleepWhileRiding\":").Append(inForce.AllowSleepWhileRiding ? "true" : "false")
		.Append(",\"allowSpectating\":").Append(inForce.AllowSpectating ? "true" : "false")
		.Append(",\"allowSpectatorFreeCamera\":").Append(inForce.AllowSpectatorFreeCamera ? "true" : "false")
		.Append(",\"spectatorMirrorEffects\":").Append(inForce.SpectatorMirrorEffects ? "true" : "false")
		.Append('}');
	return builder.ToString();
}))()
