using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use the owned host restart to check both admission orders with the same direct identity.</summary>
internal sealed class RememberedCheatGrants(CaseContext context)
{
	private readonly RemoteInventoryFixture _read = new(context);
	private string Host => context.Session.HostUrl;
	private string Guest => context.Session.MemberUrl;
	private bool _wasEnabled;
	private string _language = "";

	internal async Task BeforeRestartAsync(CancellationToken token)
	{
		_language = Text(await Review(Host, "read", token), "language");
		_wasEnabled = (await Rules(Host, token)).GetProperty("allowMemberCheatVerbs").GetBoolean();
		await SetRule(Host, "allowMemberCheatVerbs", "true", token);
		await Open(Host, "en", token);
		await CheckRow(Host, ["neither", "grant", "whitelist"], token);
		await Click("whitelist", token);
		await CheckRow(Host, ["whitelisted", "grant", "unwhitelist"], token);
		await CanGive(false, token);
		await Click("op", token);
		await CheckRow(Host, ["granted_whitelisted", "revoke", "unwhitelist"], token);
		await CanGive(true, token);
		await Click("deop", token);
		await CheckRow(Host, ["whitelisted", "grant", "unwhitelist"], token);
		await CanGive(false, token);
		await Close(Host, _language, token);
		context.Note("English host controls changed the current grant independently. Only automatic access remains before restart.");
	}

	internal async Task AfterRestartAsync(CancellationToken token)
	{
		var run = context.Session;
		var id = context.MemberId;
		Require(await run.SingleMemberIdAsync(token) == id, "returning member identity changed");
		await CanGive(true, token);
		context.Note("The verified guest joined after Continue and received automatic access.");

		// Exercise the opposite order. The host must not clear the already admitted
		// guest's grant when replacing session state from the world archive.
		await SaveContinueCycle.LeaveWorldAsync(context, token);
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, id, token);
		await SaveContinueCycle.ContinueOnlyAsync(context, token);
		context.Note(await run.WaitForMemberToFollowContinueAsync(id, token));
		await CanGive(true, token);
		var previous = Text(await Rules(Host, token), "energyRecoveryRate");
		var changed = previous == "2" ? "1" : "2";
		await SetRule(Guest, "energyRecoveryRate", changed, token);
		await SetRule(Host, "energyRecoveryRate", previous, token);
		context.Note("Guest command changed the host rule after lobby-first Continue.");
		var language = Text(await Review(Guest, "read", token), "language");
		await Open(Guest, "en", token);
		await CheckRow(Guest, ["granted"], token);
		await SetRule(Host, "allowMemberCheatVerbs", "false", token);
		await CanGive(false, token);
		var refused = await _read.ReadAsync(Guest, "console-run", token, ("line", "/gamerule energyRecoveryRate " + changed));
		// The console handles a /gamerule refusal as a valid invocation. The answer
		// and the authoritative value distinguish refusal from successful execution.
		Require(Text(refused, "key") == "cheat.refused.switch_closed", "unexpected rule response " + Text(refused, "key"));
		Require(Text(await Rules(Host, token), "energyRecoveryRate") == previous, "host rule changed while member cheats were off");
		context.Note("The guest received the switch-closed refusal and the host kept its prior value.");
		await CheckRow(Guest, ["granted"], token);
		await Close(Guest, language, token);
		await SetRule(Host, "allowMemberCheatVerbs", "true", token);
		await CanGive(true, token);
		await Open(Host, "zh", token);
		await CheckRow(Host, ["granted_whitelisted", "revoke", "unwhitelist"], token);
		await Click("unwhitelist", token);
		await CheckRow(Host, ["granted_only", "revoke", "whitelist"], token);
		await CanGive(true, token);
		await Click("deop", token);
		await CheckRow(Host, ["neither", "grant", "whitelist"], token);
		await CanGive(false, token);
		await Close(Host, _language, token);
		if (!_wasEnabled)
		{
			await SetRule(Host, "allowMemberCheatVerbs", "false", token);
		}
		context.Note("Host switch blocked execution. Chinese host controls removed automatic and current access independently.");
	}

	private Task<JsonElement> Rules(string url, CancellationToken token) => _read.ReadAsync(url, "host-rules-read", token);

	private async Task SetRule(string url, string key, string value, CancellationToken token)
	{
		var result = await _read.ReadAsync(url, "console-run", token, ("line", "/gamerule " + key + " " + value));
		Require(result.GetProperty("accepted").GetBoolean(), "rule change refused " + key + " " + Text(result, "key"));
		foreach (var side in new[] { Host, Guest })
		{
			await UntilAsync(() => Rules(side, token), s => Text(s, key).Equals(value, StringComparison.OrdinalIgnoreCase), key, token);
		}
	}

	private Task<JsonElement> CanGive(bool expected, CancellationToken token) =>
		UntilAsync(() => _read.ReadAsync(Guest, "console-registry", token),
			s => s.GetProperty("canGive").GetBoolean() == expected, "guest command access " + expected, token);

	private Task<JsonElement> Review(string url, string language, CancellationToken token) =>
		_read.ReadAsync(url, "online-window-review", token, ("language", language));

	private async Task Open(string url, string language, CancellationToken token)
	{
		await Review(url, language, token);
		await context.Session.ActionAsync(url, "open-window", token);
		await UntilAsync(() => Review(url, "read", token), s => Text(s, "language") == language && s.GetProperty("visible").GetBoolean(), "window", token);
		await context.Session.ActionAsync(url, "click", token, ("-Control", "tab.players"));
		var page = await UntilAsync(() => Review(url, "read", token), s => s.GetProperty("cheats").GetArrayLength() > 0, "member controls", token);
		await _read.ReadAsync(url, "cuo-ui-scroll", token, ("x", Center("width")), ("y", Center("height")), ("delta", "-1000"));
		string Center(string key) => (page.GetProperty(key).GetInt32() / 2).ToString(CultureInfo.InvariantCulture);
	}

	// The contextual-help case checks both languages on the live hover targets.
	// Here the visible row reports current access and future grants across a restart.
	private async Task CheckRow(string url, string[] expected, CancellationToken token)
	{
		var row = await UntilAsync(() => Review(url, "read", token),
			s => expected.All(key => s.GetProperty("cheats").EnumerateArray().Any(label => label.GetString() == key))
				&& s.GetProperty("clippedCheats").GetArrayLength() == 0, "cheat controls " + string.Join(", ", expected), token);
		context.Read(Text(row, "language") + " cheat controls", row.GetProperty("cheats"));
	}

	private Task<JsonElement> Click(string action, CancellationToken token)
	{
		var id = ulong.Parse(context.MemberId, CultureInfo.InvariantCulture);
		return context.Session.ActionAsync(Host, "click", token, ("-Control", $"member.cheat.{action}.{id:X}"));
	}

	private async Task Close(string url, string language, CancellationToken token)
	{
		await context.Session.CloseWindowAsync(url, token);
		await Review(url, language, token);
	}
}
