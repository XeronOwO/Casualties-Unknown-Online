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
		await Read(host, "close");
		Require(Number(await Read(host), "count") == 0, "cancel started a song");
		var first = await Select(host, "host");
		await Together("host MP3", first, guest);
		var heard = await Read(guest, "far", first);
		var away = await UntilAsync(() => Read(guest, "read", first), row => Number(row, "gain") == 0 && Number(row, "time") > Number(heard, "time"),
			"out of earshot", token);
		context.Read("out of earshot", away);
		await Read(guest, "near", first);
		var back = await UntilAsync(() => Read(guest, "read", first), row => Number(row, "gain") > 0.9 && Number(row, "time") > Number(away, "time"),
			"heard the current passage on return", token);
		context.Read("returned", back);
		await fixture.ReadAsync(host, "item-provide", token, ("type", "mp3player"), ("mode", "drop"));
		var dropped = await UntilAsync(() => Read(host, "read", first), row => !Flag(row, "item") && Flag(row, "audio")
			&& Number(row, "gain") > 0 && Number(row, "time") > Number(back, "time") + 0.3, "dropped player kept playing", token);
		context.Read("dropped", dropped);
		await fixture.ReadAsync(host, "item-provide", token, ("type", "mp3player"), ("mode", "pickup"));
		var picked = await UntilAsync(() => Read(host, "read", first), row => Flag(row, "item") && Flag(row, "audio")
			&& Number(row, "gain") == 1, "picked up the playing device", token);
		context.Read("picked up", picked);
		var other = await Select(guest, "guest");
		await Together("member MP3", other, host);
		var previous = await Read(host, "read", first);
		Require(Number(previous, "count") == 2 && Flag(previous, "audio"), "the other device silenced the first one");
		var replacement = await Select(host, "host replacement");
		Require(replacement != first && replacement != other, "replacement did not change selection");
		await Together("replacement", replacement, guest);
		Require(Text(await Read(guest, "read", first), "id") == "" && Flag(await Read(guest, "read", other), "audio"),
			"replacing a song must affect exactly one device");
		await context.RejoinMemberAsync(token);
		await Together("rejoined listener", replacement, guest, true);

		static bool Flag(JsonElement row, string key) => row.GetProperty(key).GetBoolean();

		Task<JsonElement> Read(string url, string mode = "read", string song = "") =>
			fixture.ReadAsync(url, "mp3-player", token, ("mode", mode), ("song", song));

		async Task<string> Select(string url, string label)
		{
			await Open(url);
			var selected = await Read(url, "play");
			context.Read(label + " pressed Play", selected);
			var id = Text(selected, "id");
			Require(id.Length == 32 && !Flag(await Read(url), "menu"), "native Play did not close the picker and start a selection " + selected);
			return id;
		}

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
			var visible = await UntilAsync(() => Read(url), row => Flag(row, "play") && Text(row, "title").EndsWith(".mp3", StringComparison.Ordinal),
				"native MP3 selector", token);
			context.Read("personal selection", visible);
			Require(Number(visible, "buttons") == 2 && !Text(visible, "layout").Contains("CUO MP3", StringComparison.Ordinal),
				"expected only native Play and Exit " + visible);
		}

		async Task Together(string label, string id, string receiver, bool late = false)
		{
			await UntilAsync(() => Read(receiver, "read", id), row => Flag(row, "playing") && Flag(row, "audio") && Number(row, "gain") > 0
				&& Number(row, "time") > 0.45f && Number(row, "first") >= 0, label + " passive playback", token);
			var pair = await Task.WhenAll(Read(host, "read", id), Read(guest, "read", id));
			context.Read(label + " host", pair[0]);
			context.Read(label + " guest", pair[1]);
			Require(pair.All(row => Flag(row, "playing") && Flag(row, "audio") && !Flag(row, "menu") && Text(row, "id") == id
				&& Number(row, "length") is > 53 and < 55 && Number(row, "samples") > 0 && Number(row, "stalls") == 0),
				label + " missing native playback " + pair[0] + " " + pair[1]);
			var listener = pair[receiver == host ? 0 : 1];
			if (late)
			{
				Require(Number(listener, "offset") > 0, "returning listener restarted the song");
			}
			else
			{
				Require(pair.All(row => Number(row, "offset") == 0) && Number(listener, "first") == 0, "missed the opening " + listener);
				Require(Number(listener, "initial") > 0 && Number(listener, "initial") < Number(listener, "pages"),
					"listener waited for the complete file " + listener);
			}
			Require(Math.Abs(Number(pair[0], "time") - Number(pair[1], "time")) < 0.35, label + " playback diverged");
		}
	}
}
