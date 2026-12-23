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
			await SetRuleAsync(context, "manual_world_speed_permission", "disabled", cancellationToken).ConfigureAwait(false);
			await SetRuleAsync(context, "energy_recovery_rate", "1", cancellationToken).ConfigureAwait(false);
			await SetRuleAsync(context, "allow_voluntary_wake", "false", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "1", false, cancellationToken).ConfigureAwait(false);

			await SetRuleAsync(context, "energy_recovery_rate", "2.5", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "2.5", false, cancellationToken).ConfigureAwait(false);
			await VerifyRecoveryAsync(context, "2.5", cancellationToken).ConfigureAwait(false);

			await SetRuleAsync(context, "energy_recovery_rate", "1", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "1", false, cancellationToken).ConfigureAwait(false);
			await VerifyRecoveryAsync(context, "1", cancellationToken).ConfigureAwait(false);
			foreach (var invalid in new[] { "0", "-1", "10.1", "NaN", "Infinity" })
			{
				var answer = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken,
					("-Text", "/gamerule energy_recovery_rate " + invalid)).ConfigureAwait(false);
				Require(StringValue(answer, "lastKey").Contains("refused", StringComparison.Ordinal),
					"invalid energy_recovery_rate " + invalid + " did not receive an explicit refusal: " + Raw(answer));
				await WaitForRulesAsync(context, "1", false, cancellationToken).ConfigureAwait(false);
			}

			var hostNap = await context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "voluntary")).ConfigureAwait(false);
			Require(StringValue(hostNap, "readiness") == "HostDisabled", "the host's voluntary nap was not gated while waking was disabled: " + Raw(hostNap));
			var hostPlayers = await ShowPlayersAsync(context, context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			RequirePlayersPageIsReadOnly(hostPlayers, "host");
			await context.Session.ActionAsync(context.Session.HostUrl, "close-window", cancellationToken).ConfigureAwait(false);
			var hostSleepHud = await WaitForSleepHudAsync(context, context.Session.HostUrl, cancellationToken).ConfigureAwait(false);
			Require(!Boolean(hostSleepHud, "wakeButton")
				&& ContainsAnyText(hostSleepHud, "sleep", "睡眠状态")
				&& ContainsAnyText(hostSleepHud, "host", "房主"),
				"the host's independent sleep HUD did not explain why early waking is disabled: " + Raw(hostSleepHud));
			var awakeMemberSleepHud = await WaitForSleepHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			Require(Boolean(awakeMemberSleepHud, "visible") && !Boolean(awakeMemberSleepHud, "wakeButton"),
				"the awake member did not see the host's sleep roster without opening the Online UI: " + Raw(awakeMemberSleepHud));
			var deniedHostWake = await context.RecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "wake")).ConfigureAwait(false);
			Require(StringValue(deniedHostWake, "wakeResult") == "HostDisabled" && Boolean(deniedHostWake, "sleeping"),
				"the disabled host wake did not leave the local player asleep: " + Raw(deniedHostWake));

			await SetRuleAsync(context, "allow_voluntary_wake", "true", cancellationToken).ConfigureAwait(false);
			await WaitForRulesAsync(context, "1", true, cancellationToken).ConfigureAwait(false);
			var memberNap = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "voluntary")).ConfigureAwait(false);
			Require(StringValue(memberNap, "readiness") == "Available", "the member did not receive permission for a voluntary wake: " + Raw(memberNap));
			var memberPlayers = await ShowPlayersAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			RequirePlayersPageIsReadOnly(memberPlayers, "member");
			await context.Session.ActionAsync(context.Session.MemberUrl, "close-window", cancellationToken).ConfigureAwait(false);
			var memberSleepHud = await WaitForSleepHudAsync(context, context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
			Require(Boolean(memberSleepHud, "wakeButton") && Boolean(memberSleepHud, "interactable"),
				"the permitted sleeper did not receive an enabled wake button on the independent HUD: " + Raw(memberSleepHud));
			await ClickWakeButtonAsync(context, context.Session.MemberUrl, memberSleepHud, cancellationToken).ConfigureAwait(false);
			var memberWake = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken, ("mode", "read")).ConfigureAwait(false);
			Require(!Boolean(memberWake, "sleeping"),
				"the member's permitted voluntary wake did not call the native wake transition: " + Raw(memberWake));

			await SetRuleAsync(context, "allow_voluntary_wake", "false", cancellationToken).ConfigureAwait(false);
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

			await SetRuleAsync(context, "allow_voluntary_wake", "true", cancellationToken).ConfigureAwait(false);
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
			var medicationSleep = await WaitForMemberSleepAsync(context, cancellationToken).ConfigureAwait(false);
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
		}
		finally
		{
			try
			{
				await SetRuleAsync(context, "manual_world_speed_permission", "disabled", CancellationToken.None).ConfigureAwait(false);
				await SetRuleAsync(context, "energy_recovery_rate", "1", CancellationToken.None).ConfigureAwait(false);
				await SetRuleAsync(context, "allow_voluntary_wake", "false", CancellationToken.None).ConfigureAwait(false);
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
			}
			catch (Exception restoreFailure)
			{
				context.Note("player-recovery-and-wake restore failed: " + restoreFailure.Message);
			}
		}
	}

	private static async Task<JsonElement?> WaitForMemberSleepAsync(CaseContext context, CancellationToken cancellationToken)
	{
		JsonElement? state = null;
		for (var attempt = 0; attempt < 50; attempt++)
		{
			state = await context.MemberRecipeAsync("sleep-wake-probe", cancellationToken,
				("mode", "read")).ConfigureAwait(false);
			if (Boolean(state, "sleeping"))
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the native medication nap did not reach the sleeping state: " + Raw(state));
	}

	private static async Task RestoreHealthyBodiesAsync(CaseContext context)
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

	private static async Task<JsonElement?> WaitForSleepHudAsync(CaseContext context, string url, CancellationToken cancellationToken)
	{
		JsonElement? state = null;
		for (var attempt = 0; attempt < 30; attempt++)
		{
			state = await context.Session.RecipeAtAsync(url, "sleep-hud-state", new Dictionary<string, string>(), cancellationToken).ConfigureAwait(false);
			if (Boolean(state, "visible"))
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the independent sleep HUD did not become visible: " + Raw(state));
	}

	private static async Task ClickWakeButtonAsync(CaseContext context, string url, JsonElement? state, CancellationToken cancellationToken)
	{
		var x = Number(state, "wakeX").ToString("0", CultureInfo.InvariantCulture);
		var y = Number(state, "wakeY").ToString("0", CultureInfo.InvariantCulture);
		var moved = await VirtualInputAsync(context, url, "move", x, y, cancellationToken).ConfigureAwait(false);
		Require(Boolean(moved, "ok"), "could not stage the virtual pointer over the wake control: " + Raw(moved));
		try
		{
			var pressed = await VirtualInputAsync(context, url, "press", x, y, cancellationToken).ConfigureAwait(false);
			Require(Boolean(pressed, "ok"), "could not press the wake control through VirtualInput: " + Raw(pressed));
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

	private static async Task SetRuleAsync(CaseContext context, string name, string value, CancellationToken cancellationToken)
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
