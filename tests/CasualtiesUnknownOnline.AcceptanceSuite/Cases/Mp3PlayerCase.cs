using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class Mp3PlayerCase : AcceptanceCase
{
	public override string Name => "mp3-player";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForCustodyAsync(token);
		await Task.WhenAll(run.CloseWindowAsync(host, token), run.CloseWindowAsync(guest, token));
		var registry = await fixture.ReadAsync(host, "console-registry", token);
		Require(!Text(registry, "names").Split(',').Contains("music"), "unexpected slash music command");
		await Open(host);
		await Read(host, "share");
		await UntilAsync(() => Read(host), row => Flag(row, "active") && Number(row, "progress") > 0, "sent first chunks", token);
		await Open(host);
		var transfer = await Read(host);
		Require(Flag(transfer, "stop") && !Flag(transfer, "playing"), "missing in-menu progress and cancel " + transfer);
		await Read(host, "close");
		var first = await Together("host MP3", "");
		await Open(guest);
		await Read(guest, "share");
		var next = await Together("member MP3", first);
		await context.RejoinMemberAsync(token);
		var joined = await Together("rejoined member", first);
		Require(joined == next, "a different song replaced the active selection on rejoin");
		await Open(host);
		await Read(host, "stop");
		await Read(host, "close");
		await UntilAsync(() => Read(guest), row => !Flag(row, "active"), "room stop", token);

		static bool Flag(JsonElement row, string key) => row.GetProperty(key).GetBoolean();

		Task<JsonElement> Read(string url, string mode = "read") => fixture.ReadAsync(url, "mp3-player", token, ("mode", mode));

		async Task Open(string url)
		{
			if (!Flag(await Read(url), "item"))
			{
				await fixture.ClearAsync(url, token);
				await fixture.ReadAsync(url, "item-provide", token, ("type", "mp3player"), ("mode", "create"));
			}
			var opened = await Read(url, "open");
			context.Read("used the native MP3", opened);
			Require(Flag(opened, "menu") && Number(opened, "charge") < Number(opened, "before"), "the item did not open or drain " + opened);
			await Read(url, "load");
			var visible = await UntilAsync(() => Read(url), row => Flag(row, "sharing") && Flag(row, "rendered") && Text(row, "title").EndsWith(".mp3", StringComparison.Ordinal),
				"native MP3 selector and shared action", token);
			var painted = await UntilAsync(() => Read(url), row => Flag(row, "rendered") && Number(row, "frame") > Number(visible, "frame") + 2,
				"rendered MP3 menu", token);
			context.Read("personal selection", painted);
		}

		async Task<string> Together(string label, string excluded)
		{
			var ready = await UntilAsync(() => Read(guest), row => Flag(row, "playing") && Text(row, "id") != excluded
				&& Number(row, "time") > 0.35f, label + " playback", token);
			var pair = await Task.WhenAll(Read(host), Read(guest));
			context.Read(label + " host", pair[0]);
			context.Read(label + " guest", pair[1]);
			var identity = Text(ready, "id");
			Require(pair.All(row => Flag(row, "playing") && Flag(row, "audio") && Text(row, "id") == identity
				&& Number(row, "length") is > 53 and < 55 && Number(row, "samples") > 0), label + " missing native audio " + pair[0] + " " + pair[1]);
			Require(Math.Abs(Number(pair[0], "time") - Number(pair[1], "time")) < 0.35, label + " playback diverged");
			return identity;
		}
	}
}
