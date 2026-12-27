using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Checks live host-rule replication, the patched recovery term and voluntary/forced wake outcomes.</summary>
internal sealed class PlayerRecoveryAndWakeCase : AcceptanceCase
{
	public override string Name => "player-recovery-and-wake";

	public override CaseLeftovers Leaves => CaseLeftovers.Rules | CaseLeftovers.Body;

	public override CaseCost Cost => CaseCost.InRun;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		string? sleepingPillsInstanceId = null;
		string? mushtailInstanceId = null;
		try
		{
			await context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "clear")).ConfigureAwait(false);
			await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "clear")).ConfigureAwait(false);
			await RestoreHealthyBodiesAsync(context).ConfigureAwait(false);
			await SetRuleAsync(context, "manualWorldSpeedPermission", "disabled", cancellationToken).ConfigureAwait(false);
			await SetRuleAsync(context, "energyRecoveryRate", "1", cancellationToken).ConfigureAwait(false);
			await SetRuleAsync(context, "allowVoluntaryWake", "false", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "1", false, cancellationToken).ConfigureAwait(false);

			// The retail native console can remain open when the acceptance session enters this case.
			// The HUD correctly yields to it, so close it before judging the ordinary-play surface.
			await context.RecipeAsync("console-close", cancellationToken).ConfigureAwait(false);
			await context.MemberRecipeAsync("console-close", cancellationToken).ConfigureAwait(false);
			var hostForeground = await context.Session.RecipeAtAsync(context.Session.HostUrl,
				"sleep-hud-state", new Dictionary<string, string>(), cancellationToken).ConfigureAwait(false);
			var memberForeground = await context.Session.RecipeAtAsync(context.Session.MemberUrl,
				"sleep-hud-state", new Dictionary<string, string>(), cancellationToken).ConfigureAwait(false);
			Require(!Boolean(hostForeground, "nativeConsoleActive") && !Boolean(memberForeground, "nativeConsoleActive"),
				"the native game console remained open before ordinary-play sleep HUD checks: host "
				+ Raw(hostForeground) + "; member " + Raw(memberForeground));

			await SetRuleAsync(context, "energyRecoveryRate", "2.5", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "2.5", false, cancellationToken).ConfigureAwait(false);
			await VerifyRecoveryAsync(context, "2.5", cancellationToken).ConfigureAwait(false);

			await SetRuleAsync(context, "energyRecoveryRate", "1", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "1", false, cancellationToken).ConfigureAwait(false);
			await VerifyRecoveryAsync(context, "1", cancellationToken).ConfigureAwait(false);
			foreach (var invalid in new[] { "0", "-1", "10.1", "NaN", "Infinity" })
			{
				var answer = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken,
					("-Text", "/gamerule energyRecoveryRate " + invalid)).ConfigureAwait(false);
				Require(StringValue(answer, "lastKey").Contains("refused", StringComparison.Ordinal),
					"invalid energyRecoveryRate " + invalid + " did not receive an explicit refusal: " + Raw(answer));
				await WaitForRulesAsync(context, "1", false, cancellationToken).ConfigureAwait(false);
			}

			// Keep one player awake through each measurement. If both sleep,
			// fast-forward can end both naps before the HUD interactions below.
			foreach (var side in new[] { "host", "member" })
			{
				Task<JsonElement?> Nap(string mode) => side == "host"
					? context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", mode))
					: context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", mode));
				await Nap("prepare-nap").ConfigureAwait(false);
				Require(Boolean(await Nap("nap").ConfigureAwait(false), "nativeNapStarted"), side + " could not start a nap");
				await WaitForSleepAsync(context, cancellationToken, side == "host").ConfigureAwait(false);
				foreach (var rate in new[] { "0.5", "2.5", "1" })
				{
					await SetRuleAsync(context, "energyRecoveryRate", rate, cancellationToken).ConfigureAwait(false);
					await WaitForRulesAsync(context, rate, false, cancellationToken).ConfigureAwait(false);
					await VerifyMoodAsync(context, side, rate, "ordinary", cancellationToken).ConfigureAwait(false);
				}
			}
			await RestoreHealthyBodiesAsync(context).ConfigureAwait(false);

			var hostNap = await context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "voluntary")).ConfigureAwait(false);
			Require(StringValue(hostNap, "readiness") == "HostDisabled", "the host's voluntary nap was not gated while waking was disabled: " + Raw(hostNap));
			var hostPlayers = await ShowPlayersAsync(context, context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			RequirePlayersPageIsReadOnly(hostPlayers, "host");
			await context.Session.ActionAsync(context.Session.HostUrl, "close-window", cancellationToken).ConfigureAwait(false);
			var hostSleepHud = await WaitForSleepHudAsync(context, context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(hostSleepHud, "wakeButton") && !Boolean(hostSleepHud, "closeButton")
				&& Boolean(hostSleepHud, "toggleButton") && !Boolean(hostSleepHud, "expanded")
				&& ContainsAnyText(hostSleepHud, "sleep", "睡眠中")
				&& Boolean(hostSleepHud, "summaryFits")
				&& ContainsAnyText(hostSleepHud, "details", "详情")
				&& ContainsAnyText(hostSleepHud, "host", "房主"),
				"the host's sleep HUD was not compact or did not explain the disabled wake: " + Raw(hostSleepHud));
			await ClickSleepHudToggleAsync(context, context.Session.HostUrl, hostSleepHud, cancellationToken).ConfigureAwait(false);
			var expandedHostSleepHud = await WaitForSleepHudExpansionAsync(context, context.Session.HostUrl, true, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(expandedHostSleepHud, "closeButton")
				&& ContainsAnyText(expandedHostSleepHud, "sleeping", "正在睡觉")
				&& ContainsAnyText(expandedHostSleepHud, "awake", "清醒")
				&& ContainsAnyText(expandedHostSleepHud, "collapse", "收起"),
				"the requested sleep details did not expose both roster groups and a way back to compact view: " + Raw(expandedHostSleepHud));
			await ClickSleepHudToggleAsync(context, context.Session.HostUrl, expandedHostSleepHud, cancellationToken).ConfigureAwait(false);
			var collapsedHostSleepHud = await WaitForSleepHudExpansionAsync(context, context.Session.HostUrl, false, cancellationToken).ConfigureAwait(false);
			Require(ContainsAnyText(collapsedHostSleepHud, "details", "详情"),
				"the sleep roster did not return to its compact control after collapse: " + Raw(collapsedHostSleepHud));

			var nativeConsole = await context.RecipeAsync("native-console-route", cancellationToken, ("line", "toggle")).ConfigureAwait(false);
			Require(Boolean(nativeConsole, "active"), "the game's native console did not open for foreground-priority verification: " + Raw(nativeConsole));
			var hiddenSleepHud = await WaitForSleepHudVisibilityAsync(context, context.Session.HostUrl, false, cancellationToken).ConfigureAwait(false);
			Require(Boolean(hiddenSleepHud, "nativeConsoleActive"),
				"the sleep HUD was not yielding while the native console owned keyboard input: " + Raw(hiddenSleepHud));
			await context.RecipeAsync("console-close", CancellationToken.None).ConfigureAwait(false);
			var resumedSleepHud = await WaitForSleepHudAsync(context, context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(resumedSleepHud, "expanded") && !Boolean(resumedSleepHud, "closeButton")
				&& ContainsAnyText(resumedSleepHud, "details", "详情"),
				"the sleep HUD did not resume in its compact state after native console input ended: " + Raw(resumedSleepHud));
			await ClickSleepHudToggleAsync(context, context.Session.HostUrl, resumedSleepHud, cancellationToken).ConfigureAwait(false);
			var reopenedHost = await WaitForSleepHudExpansionAsync(context, context.Session.HostUrl, true, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(reopenedHost, "closeButton") && ContainsAnyText(reopenedHost, "collapse", "收起"),
				"the host could not reopen the same roster after using the console: " + Raw(reopenedHost));
			context.Read("host reopened sleep details", reopenedHost);
			var awakeMemberSleepHud = await WaitForSleepHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			Require(Boolean(awakeMemberSleepHud, "visible") && !Boolean(awakeMemberSleepHud, "wakeButton")
				&& !Boolean(awakeMemberSleepHud, "expanded") && !Boolean(awakeMemberSleepHud, "closeButton"),
				"the awake member did not see the host's sleep roster without opening the Online UI: " + Raw(awakeMemberSleepHud));
			var deniedHostWake = await context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "wake")).ConfigureAwait(false);
			Require(StringValue(deniedHostWake, "wakeResult") == "HostDisabled" && Boolean(deniedHostWake, "sleeping"),
				"the disabled host wake did not leave the local player asleep: " + Raw(deniedHostWake));

			await SetRuleAsync(context, "allowVoluntaryWake", "true", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "1", true, cancellationToken).ConfigureAwait(false);
			var memberNap = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "voluntary")).ConfigureAwait(false);
			Require(StringValue(memberNap, "readiness") == "Available", "the member did not receive permission for a voluntary wake: " + Raw(memberNap));
			var changedHostSleepHud = await WaitForSleepHudExpansionAsync(context, context.Session.HostUrl, false, cancellationToken, "2/2").ConfigureAwait(false);
			Require(!Boolean(changedHostSleepHud, "expanded") && ContainsAnyText(changedHostSleepHud, "2/2")
				&& Boolean(changedHostSleepHud, "summaryFits")
				&& Boolean(changedHostSleepHud, "wakeButton")
				&& Math.Abs(Number(changedHostSleepHud, "wakeY") - Number(changedHostSleepHud, "toggleY")) < 1f,
				"a changed sleep roster did not restore a one-line count and same-row controls for the host: " + Raw(changedHostSleepHud));
			var memberPlayers = await ShowPlayersAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			RequirePlayersPageIsReadOnly(memberPlayers, "member");
			await context.Session.ActionAsync(context.Session.MemberUrl, "close-window", cancellationToken).ConfigureAwait(false);
			var memberSleepHud = await WaitForSleepHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			Require(Boolean(memberSleepHud, "wakeButton") && Boolean(memberSleepHud, "interactable")
				&& Boolean(memberSleepHud, "summaryFits")
				&& Math.Abs(Number(memberSleepHud, "wakeY") - Number(memberSleepHud, "toggleY")) < 1f,
				"the permitted sleeper did not receive a one-line count and aligned wake control on the independent HUD: " + Raw(memberSleepHud));
			for (var pass = 0; pass < 2; pass++)
			{
				await ClickSleepHudToggleAsync(context, context.Session.MemberUrl, memberSleepHud, cancellationToken).ConfigureAwait(false);
				var details = await WaitForSleepHudExpansionAsync(context, context.Session.MemberUrl, true, cancellationToken).ConfigureAwait(false);
				Require(!Boolean(details, "closeButton") && Boolean(details, "interactable"),
					"member details lost the wake action or allowed dismissal: " + Raw(details));
				await ClickSleepHudToggleAsync(context, context.Session.MemberUrl, details, cancellationToken).ConfigureAwait(false);
				memberSleepHud = await WaitForSleepHudExpansionAsync(context, context.Session.MemberUrl, false, cancellationToken).ConfigureAwait(false);
				Require(!Boolean(memberSleepHud, "closeButton") && Boolean(memberSleepHud, "interactable")
					&& Boolean(memberSleepHud, "toggleButton") && ContainsAnyText(memberSleepHud, "2/2"),
					"the unchanged roster did not keep both actions available: " + Raw(memberSleepHud));
			}

			context.Read("member compact controls after two cycles", memberSleepHud);
			await ClickWakeButtonAsync(context, context.Session.MemberUrl, memberSleepHud, cancellationToken).ConfigureAwait(false);
			var memberWake = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "read")).ConfigureAwait(false);
			Require(!Boolean(memberWake, "sleeping"),
				"the member's permitted voluntary wake did not call the native wake transition: " + Raw(memberWake));

			await SetRuleAsync(context, "allowVoluntaryWake", "false", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "1", false, cancellationToken).ConfigureAwait(false);
			var disabledNap = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "voluntary")).ConfigureAwait(false);
			memberPlayers = await ShowPlayersAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			RequirePlayersPageIsReadOnly(memberPlayers, "member with waking disabled");
			await context.Session.ActionAsync(context.Session.MemberUrl, "close-window", cancellationToken).ConfigureAwait(false);
			var disabledHud = await WaitForSleepHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(disabledHud, "wakeButton") && ContainsAnyText(disabledHud, "host", "房主"),
				"the disabled sleeper's independent HUD did not explain the host restriction: " + Raw(disabledHud));
			var disabledWake = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "wake")).ConfigureAwait(false);
			Require(StringValue(disabledWake, "wakeResult") == "HostDisabled" && Boolean(disabledWake, "sleeping"),
				"the member's denied voluntary wake did not remain asleep: " + Raw(disabledWake));
			Require(StringValue(disabledNap, "readiness") == "HostDisabled", "the member did not observe the disabled host rule: " + Raw(disabledNap));

			await SetRuleAsync(context, "allowVoluntaryWake", "true", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "1", true, cancellationToken).ConfigureAwait(false);
			var forcedNap = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "forced")).ConfigureAwait(false);
			var forcedHud = await WaitForSleepHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(forcedHud, "wakeButton") && ContainsAnyText(forcedHud, "effect", "效果"),
				"a forced sleeper did not see the reason waking is unavailable: " + Raw(forcedHud));
			var forcedWake = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "wake")).ConfigureAwait(false);
			Require(StringValue(forcedNap, "readiness") == "ForcedSleep", "the forced-sleep fixture became voluntarily wakeable: " + Raw(forcedNap));
			Require(StringValue(forcedWake, "wakeResult") == "ForcedSleep" && Boolean(forcedWake, "sleeping"),
				"the forced sleeper was woken despite the host setting: " + Raw(forcedWake));
			await context.MemberRecipeAsync("sleep-wake-probe", CancellationToken.None, ("mode", "clear")).ConfigureAwait(false);
			await RestoreHealthyBodiesAsync(context).ConfigureAwait(false);

			await WaitForSleepHudVisibilityAsync(context, context.Session.HostUrl, false, cancellationToken).ConfigureAwait(false);
			await WaitForSleepHudVisibilityAsync(context, context.Session.MemberUrl, false, cancellationToken).ConfigureAwait(false);

			var sleepingPills = await context.MemberRecipeAsync("item-provide", cancellationToken,
				("type", "sleepingpills"), ("mode", "create")).ConfigureAwait(false);
			context.Read("native sleeping-pill item grant", sleepingPills);
			Require(Boolean(sleepingPills, "ok") && Boolean(sleepingPills, "onBody"),
				"could not create and carry the native sleeping-pill medicine: " + Raw(sleepingPills));
			sleepingPillsInstanceId = StringValue(sleepingPills, "instanceId");
			Require(ulong.TryParse(sleepingPillsInstanceId, NumberStyles.None, CultureInfo.InvariantCulture, out var pillInstanceId)
				&& pillInstanceId > 0,
				"the created sleeping-pill item did not receive a cleanup identity: " + Raw(sleepingPills));
			var consumedPills = await context.MemberRecipeAsync("item-use", cancellationToken,
				("type", "sleepingpills"), ("aim-x", "0"), ("aim-y", "0")).ConfigureAwait(false);
			context.Read("native sleeping-pill item use", consumedPills);
			Require(Boolean(consumedPills, "ok") && Boolean(consumedPills, "usable"),
				"the native sleeping-pill item did not reach Body.UseItem: " + Raw(consumedPills));
			var pillState = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken,
				("mode", "read")).ConfigureAwait(false);
			context.Read("sleeping-pill body state after consumption", pillState);
			Require(Boolean(pillState, "ok") && Number(pillState, "sleepingPillsAmount") > 250,
				"real sleeping-pill consumption did not create its native body effect: " + Raw(pillState));
			var nativeNap = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken,
				("mode", "medication-nap")).ConfigureAwait(false);
			context.Read("native WoundView medication nap request", nativeNap);
			Require(Boolean(nativeNap, "nativeNapStarted") && Boolean(nativeNap, "canTakeNap"),
				"the sleeping-pill component did not open the native WoundView nap path: " + Raw(nativeNap));
			var medicationSleep = await WaitForSleepAsync(context, cancellationToken).ConfigureAwait(false);
			context.Read("native medication nap state", medicationSleep);
			Require(Boolean(medicationSleep, "voluntaryNap")
				&& StringValue(medicationSleep, "readiness") == "ForcedSleep"
				&& Number(medicationSleep, "sleepingPillsAmount") > 250,
				"real medication-assisted native sleep was not distinguished from a voluntary wake: " + Raw(medicationSleep));
			var medicationHud = await WaitForSleepHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			var hostMedicationHud = await WaitForSleepHudAsync(context, context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			context.Read("member medication sleep HUD", medicationHud);
			context.Read("host medication sleep roster", hostMedicationHud);
			Require(Boolean(medicationHud, "visible") && !Boolean(medicationHud, "wakeButton")
				&& ContainsAnyText(medicationHud, "effect", "效果"),
				"the local medication sleeper did not see the forced-sleep HUD explanation: " + Raw(medicationHud));
			Require(Boolean(hostMedicationHud, "visible") && !Boolean(hostMedicationHud, "wakeButton"),
				"the awake host did not see the medication sleeper on the independent sleep HUD: " + Raw(hostMedicationHud));
			var deniedMedicationWake = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken,
				("mode", "wake")).ConfigureAwait(false);
			context.Read("native medication wake refusal", deniedMedicationWake);
			Require(StringValue(deniedMedicationWake, "wakeResult") == "ForcedSleep" && Boolean(deniedMedicationWake, "sleeping"),
				"the voluntary action ended sleep after real sleeping-pill consumption: " + Raw(deniedMedicationWake));
			await SetRuleAsync(context, "energyRecoveryRate", "2.5", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "2.5", true, cancellationToken).ConfigureAwait(false);
			await VerifyMoodAsync(context, "member", "2.5", "pills", cancellationToken).ConfigureAwait(false);
			await context.MemberRecipeAsync("sleep-wake-probe", CancellationToken.None, ("mode", "clear")).ConfigureAwait(false);
			await RestoreHealthyBodiesAsync(context).ConfigureAwait(false);

			var mushtail = await context.MemberRecipeAsync("item-provide", cancellationToken,
				("type", "mushtail"), ("mode", "create")).ConfigureAwait(false);
			context.Read("native mushtail item grant", mushtail);
			Require(Boolean(mushtail, "ok") && Boolean(mushtail, "onBody"),
				"could not create and carry the native mushtail item: " + Raw(mushtail));
			mushtailInstanceId = StringValue(mushtail, "instanceId");
			Require(ulong.TryParse(mushtailInstanceId, NumberStyles.None, CultureInfo.InvariantCulture, out var mushtailId)
				&& mushtailId > 0,
				"the created mushtail item did not receive a cleanup identity: " + Raw(mushtail));
			var usedMushtail = await context.MemberRecipeAsync("item-use", cancellationToken,
				("type", "mushtail"), ("aim-x", "0"), ("aim-y", "0")).ConfigureAwait(false);
			context.Read("native mushtail item use", usedMushtail);
			Require(Boolean(usedMushtail, "ok") && Boolean(usedMushtail, "usable"),
				"the native mushtail item did not reach Body.UseItem: " + Raw(usedMushtail));
			Require(Number(usedMushtail, "immediateMood") == 12, "the mushroom's immediate mood bonus changed: " + Raw(usedMushtail));
			var mushtailSleep = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken,
				("mode", "read")).ConfigureAwait(false);
			context.Read("native mushtail sleep state", mushtailSleep);
			Require(Boolean(mushtailSleep, "sleeping") && StringValue(mushtailSleep, "readiness") == "ForcedSleep"
				&& Number(mushtailSleep, "sleepingPillsAmount") > 100,
				"real mushtail use did not preserve its native forced-sleep effect: " + Raw(mushtailSleep));
			var mushtailHud = await WaitForSleepHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			var hostMushtailHud = await WaitForSleepHudAsync(context, context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			context.Read("member mushtail sleep HUD", mushtailHud);
			context.Read("host mushtail sleep roster", hostMushtailHud);
			Require(Boolean(mushtailHud, "visible") && !Boolean(mushtailHud, "wakeButton")
				&& ContainsAnyText(mushtailHud, "effect", "效果"),
				"the mushtail sleeper did not see the forced-sleep HUD explanation: " + Raw(mushtailHud));
			Require(Boolean(hostMushtailHud, "visible") && !Boolean(hostMushtailHud, "wakeButton"),
				"the awake host did not see the mushtail sleeper on the independent sleep HUD: " + Raw(hostMushtailHud));
			var deniedMushtailWake = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken,
				("mode", "wake")).ConfigureAwait(false);
			context.Read("native mushtail wake refusal", deniedMushtailWake);
			Require(StringValue(deniedMushtailWake, "wakeResult") == "ForcedSleep" && Boolean(deniedMushtailWake, "sleeping"),
				"the voluntary action ended sleep after real mushtail use: " + Raw(deniedMushtailWake));
			await VerifyMoodAsync(context, "member", "2.5", "mushtail", cancellationToken).ConfigureAwait(false);
			var repeat = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "medication-nap")).ConfigureAwait(false);
			Require(Boolean(repeat, "nativeNapStarted"), "the residual effect did not allow another nap: " + Raw(repeat));
			var next = await WaitForSleepAsync(context, cancellationToken).ConfigureAwait(false);
			Require(StringValue(next, "readiness") == "ForcedSleep", "the second nap lost its medication: " + Raw(next));
			await VerifyMoodAsync(context, "member", "2.5", "second mushtail nap", cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			try
			{
				await SetRuleAsync(context, "manualWorldSpeedPermission", "disabled", CancellationToken.None).ConfigureAwait(false);
				await SetRuleAsync(context, "energyRecoveryRate", "1", CancellationToken.None).ConfigureAwait(false);
				await SetRuleAsync(context, "allowVoluntaryWake", "false", CancellationToken.None).ConfigureAwait(false);
				await context.RecipeAsync("sleep-wake-probe", CancellationToken.None, ("mode", "clear")).ConfigureAwait(false);
				await context.MemberRecipeAsync("sleep-wake-probe", CancellationToken.None, ("mode", "clear")).ConfigureAwait(false);
				foreach (var instanceId in new[] { sleepingPillsInstanceId, mushtailInstanceId })
				{
					if (!string.IsNullOrWhiteSpace(instanceId))
					{
						try
						{
							await context.MemberRecipeAsync("item-drop-id", CancellationToken.None,
								("instanceId", instanceId)).ConfigureAwait(false);
						}
						catch (Exception dropFailure)
						{
							context.Note("test-created sleep item cleanup failed for " + instanceId + ": " + dropFailure.Message);
						}
					}
				}
				await RestoreHealthyBodiesAsync(context).ConfigureAwait(false);
				await context.Session.ActionAsync(context.Session.HostUrl, "close-window", CancellationToken.None).ConfigureAwait(false);
				await context.Session.ActionAsync(context.Session.MemberUrl, "close-window", CancellationToken.None).ConfigureAwait(false);
				await context.RecipeAsync("console-close", CancellationToken.None).ConfigureAwait(false);
				await context.MemberRecipeAsync("console-close", CancellationToken.None).ConfigureAwait(false);
			}
			catch (Exception restoreFailure)
			{
				context.Note("player-recovery-and-wake restore failed: " + restoreFailure.Message);
			}
		}
	}

	private static async Task<JsonElement?> WaitForSleepAsync(CaseContext context, CancellationToken cancellationToken, bool host = false)
	{
		JsonElement? state = null;
		for (var attempt = 0; attempt < 50; attempt++)
		{
			state = host
				? await context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "read")).ConfigureAwait(false)
				: await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "read")).ConfigureAwait(false);
			if (Boolean(state, "sleeping"))
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the native nap did not reach the sleeping state: " + Raw(state));
	}

	internal static async Task RestoreHealthyBodiesAsync(CaseContext context)
	{
		var host = await context.RecipeAsync("native-heal", CancellationToken.None).ConfigureAwait(false);
		var member = await context.MemberRecipeAsync("native-heal", CancellationToken.None).ConfigureAwait(false);
		Require(Boolean(host, "ok") && Boolean(member, "ok"), "could not restore both bodies after sleep recovery checks");
		await context.RecipeAsync("console-layout", CancellationToken.None, ("mode", "close")).ConfigureAwait(false);
		await context.MemberRecipeAsync("console-layout", CancellationToken.None, ("mode", "close")).ConfigureAwait(false);
	}

	private static async Task<JsonElement?> ShowPlayersAsync(CaseContext context, string url, CancellationToken cancellationToken)
	{
		await context.Session.ActionAsync(url, "open-window", cancellationToken).ConfigureAwait(false);
		JsonElement? state = null;
		for (var attempt = 0; attempt < 20; attempt++)
		{
			state = await context.Session.ActionAsync(url, "state", cancellationToken).ConfigureAwait(false);
			if (HasControl(state, "tab.players"))
			{
				break;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		Require(HasControl(state, "tab.players"), "the Players tab did not become available: " + Raw(state));
		await context.Session.ActionAsync(url, "click", cancellationToken, ("-Control", "tab.players")).ConfigureAwait(false);
		for (var attempt = 0; attempt < 20; attempt++)
		{
			state = await context.Session.ActionAsync(url, "state", cancellationToken).ConfigureAwait(false);
			if (StringValue(state, "page") == "Players")
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the Players page did not open: " + Raw(state));
	}

	private static bool HasControl(JsonElement? reading, string control) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty("controls", out var controls)
		&& controls.ValueKind == JsonValueKind.Array
		&& controls.EnumerateArray().Any(value => value.ValueKind == JsonValueKind.String
			&& string.Equals(value.GetString(), control, StringComparison.Ordinal));

	private static void RequirePlayersPageIsReadOnly(JsonElement? reading, string side)
	{
		Require(!HasControl(reading, "players.sleep.wake"), side + " Players page still owns the sleep action: " + Raw(reading));
		if (reading is { ValueKind: JsonValueKind.Object } element
			&& element.TryGetProperty("controls", out var controls)
			&& controls.ValueKind == JsonValueKind.Array)
		{
			var duplicated = controls.EnumerateArray()
				.Where(value => value.ValueKind == JsonValueKind.String)
				.Select(value => value.GetString() ?? string.Empty)
				.FirstOrDefault(id => id.StartsWith("member.", StringComparison.Ordinal) || id.StartsWith("players.sleep.", StringComparison.Ordinal));
			Require(duplicated is null, side + " Players page still offers gameplay actions: " + duplicated);
		}
	}

	internal static Task<JsonElement?> WaitForSleepHudAsync(CaseContext context, string url, CancellationToken cancellationToken) =>
		WaitForSleepHudVisibilityAsync(context, url, true, cancellationToken);

	private static async Task<JsonElement?> WaitForSleepHudVisibilityAsync(CaseContext context, string url, bool visible, CancellationToken cancellationToken)
	{
		JsonElement? state = null;
		for (var attempt = 0; attempt < 30; attempt++)
		{
			state = await context.Session.RecipeAtAsync(url, "sleep-hud-state", new Dictionary<string, string>(), cancellationToken).ConfigureAwait(false);
			if (Boolean(state, "visible") == visible && (!visible || HasSleepLayout(state)))
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the sleep HUD did not reach visible=" + visible + ": " + Raw(state));
	}

	// Unity can expose old and new rows together between a panel rebuild and the layout pass.
	private static bool HasSleepLayout(JsonElement? state) =>
		Boolean(state, "canvasEnabled") && Number(state, "panelHeight") > 0
		&& Boolean(state, "toggleButton") && Number(state, "toggleY") > 0
		&& !(ContainsAnyText(state, "details", "详情") && ContainsAnyText(state, "collapse", "收起"));

	private static async Task<JsonElement?> WaitForSleepHudExpansionAsync(CaseContext context, string url, bool expanded,
		CancellationToken cancellationToken, string? expectedCount = null)
	{
		JsonElement? state = null;
		for (var attempt = 0; attempt < 30; attempt++)
		{
			state = await context.Session.RecipeAtAsync(url, "sleep-hud-state", new Dictionary<string, string>(), cancellationToken).ConfigureAwait(false);
			if (Boolean(state, "visible") && HasSleepLayout(state) && Boolean(state, "expanded") == expanded
				&& (expectedCount is null || ContainsAnyText(state, expectedCount)))
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the visible sleep HUD did not reach expanded=" + expanded + ": " + Raw(state));
	}

	private static Task ClickSleepHudToggleAsync(CaseContext context, string url, JsonElement? state, CancellationToken cancellationToken) =>
		ClickSleepHudButtonAsync(context, url, state, "toggleX", "toggleY", "details/collapse", cancellationToken);

	internal static Task ClickWakeButtonAsync(CaseContext context, string url, JsonElement? state, CancellationToken cancellationToken) =>
		ClickSleepHudButtonAsync(context, url, state, "wakeX", "wakeY", "wake", cancellationToken);

	private static async Task ClickSleepHudButtonAsync(CaseContext context, string url, JsonElement? state, string xName, string yName, string label, CancellationToken cancellationToken)
	{
		var x = Number(state, xName).ToString("0", CultureInfo.InvariantCulture);
		var y = Number(state, yName).ToString("0", CultureInfo.InvariantCulture);
		var moved = await VirtualInputAsync(context, url, "move", x, y, cancellationToken).ConfigureAwait(false);
		Require(Boolean(moved, "ok"), "could not stage the virtual pointer over the sleep " + label + " control: " + Raw(moved));
		try
		{
			var pressed = await VirtualInputAsync(context, url, "press", x, y, cancellationToken).ConfigureAwait(false);
			Require(Boolean(pressed, "ok"), "could not press the sleep " + label + " control through VirtualInput: " + Raw(pressed));
			await Task.Delay(TimeSpan.FromMilliseconds(120), cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			await VirtualInputAsync(context, url, "release", x, y, CancellationToken.None).ConfigureAwait(false);
			await VirtualInputAsync(context, url, "uninstall", "0", "0", CancellationToken.None).ConfigureAwait(false);
		}
	}

	private static Task<JsonElement?> VirtualInputAsync(CaseContext context, string url, string mode, string x, string y, CancellationToken cancellationToken) =>
		context.Session.RecipeAtAsync(url, "virtual-input", new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["mode"] = mode,
			["x"] = x,
			["y"] = y,
			["button"] = "0",
		}, cancellationToken);

	private static bool ContainsAnyText(JsonElement? reading, params string[] needles)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("texts", out var texts)
			|| texts.ValueKind != JsonValueKind.Array)
		{
			return false;
		}

		return texts.EnumerateArray().Any(text => text.ValueKind == JsonValueKind.String
			&& needles.Any(needle => (text.GetString() ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase)));
	}

	internal static async Task SetRuleAsync(CaseContext context, string name, string value, CancellationToken cancellationToken)
	{
		var answer = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken,
			("-Text", "/gamerule " + name + " " + value)).ConfigureAwait(false);
		Require(Boolean(answer, "applied"), "the console refused '/gamerule " + name + " " + value + "': " + Raw(answer));
	}

	private static async Task WaitForRulesAsync(CaseContext context, string rate, bool allowWake, CancellationToken cancellationToken)
	{
		JsonElement? lastHost = null;
		JsonElement? lastMember = null;
		for (var attempt = 0; attempt < 24; attempt++)
		{
			lastHost = await context.RecipeAsync("host-rules-read", cancellationToken).ConfigureAwait(false);
			lastMember = await context.MemberRecipeAsync("host-rules-read", cancellationToken).ConfigureAwait(false);
			if (Scalar(lastHost, "energyRecoveryRate") == rate
				&& Scalar(lastMember, "energyRecoveryRate") == rate
				&& Boolean(lastHost, "allowVoluntaryWake") == allowWake
				&& Boolean(lastMember, "allowVoluntaryWake") == allowWake)
			{
				return;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("host and member did not converge on the recovery and wake rules: host=" + Raw(lastHost) + "; member=" + Raw(lastMember));
	}

	private static async Task VerifyMoodAsync(CaseContext context, string side, string rate, string source, CancellationToken token)
	{
		var end = source == "ordinary" && rate != "1" ? "no" : "yes";
		var step = side == "host"
			? await context.RecipeAsync("sleep-mood-step", token, ("rate", rate), ("end", end)).ConfigureAwait(false)
			: await context.MemberRecipeAsync("sleep-mood-step", token, ("rate", rate), ("end", end)).ConfigureAwait(false);
		context.Read($"{side} {source} recovery x{rate}", step);
		Require(Boolean(step, "ok") && (source == "ordinary" || Number(step, "medication") > 0),
			$"{side} native mood or energy changed unexpectedly during {source} at {rate}: " + Raw(step));
	}

	private static async Task VerifyRecoveryAsync(CaseContext context, string rate, CancellationToken cancellationToken)
	{
		await VerifyRecoveryOnAsync(context, "host", rate, cancellationToken).ConfigureAwait(false);
		await VerifyRecoveryOnAsync(context, "member", rate, cancellationToken).ConfigureAwait(false);
	}

	private static async Task VerifyRecoveryOnAsync(CaseContext context, string side, string rate, CancellationToken cancellationToken)
	{
		var reading = side == "host"
			? await context.RecipeAsync("sleep-recovery-probe", cancellationToken).ConfigureAwait(false)
			: await context.MemberRecipeAsync("sleep-recovery-probe", cancellationToken).ConfigureAwait(false);
		Require(Scalar(reading, "rate") == rate, side + " recovery patch read the wrong live rate: " + Raw(reading));
		if (reading is not { ValueKind: JsonValueKind.Object } objectValue
			|| !objectValue.TryGetProperty("samples", out var samples)
			|| samples.ValueKind != JsonValueKind.Array
			|| samples.GetArrayLength() != 4)
		{
			throw new AssertionException(side + " recovery patch did not expose all native sleep qualities: " + Raw(reading));
		}
		foreach (var sample in samples.EnumerateArray())
		{
			var original = Number(sample, "original");
			var scaled = Number(sample, "scaled");
			var expected = Number(sample, "expected");
			Require(Math.Abs(scaled - expected) < 0.001, side + " recovery term was not scaled by " + rate + ": " + sample.GetRawText());
			Require(original > 0, side + " native sleep-quality fixture returned no recovery term: " + sample.GetRawText());
		}
	}

	private static string Scalar(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var value)
			? value.ToString()
			: string.Empty;

	private static double Number(JsonElement element, string property) =>
		element.TryGetProperty(property, out var value) && value.TryGetDouble(out var number) ? number : double.NaN;

	private static double Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element ? Number(element, property) : double.NaN;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static string StringValue(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
