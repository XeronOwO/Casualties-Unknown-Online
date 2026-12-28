using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class ModStartupCase : AcceptanceCase
{
	public override string Name => "mod-startup";
	public override CaseCost Cost => CaseCost.ClientRestart;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var guest = session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Require(!string.IsNullOrEmpty(context.PidsPath) && !string.IsNullOrEmpty(context.SaveRoot), "requires owned launch");
		await context.WaitForCustodyAsync(token);
		var initial = await State(host);
		var pinyin = Has(initial, "active", "cuo.pinyinsearch");
		string[] ids = pinyin ? ["cuo.pinyinsearch", "cuo.recursivecrafting"] : ["cuo.recursivecrafting"];
		await Check(host, true, "initial host");
		await Check(guest, true, "initial guest");
		var original = Text(await Locale("read"), "language");
		await session.CloseWindowAsync(host, token);
		await Open("en", "Mods");
		var filtered = await Menu("find-" + ids[0]);
		Require(filtered.GetProperty("entries").GetArrayLength() == 1, "search did not isolate optional mod");
		var pending = await Change(ids[0], true, "Disabled", "Restart");
		Require(Text(pending, "query") == ids[0], "search lost after keyboard toggle");
		await Change(ids[0], false, "Enabled", null);
		await Menu("clear");
		await Open("zh", "模组");
		foreach (var id in ids)
		{
			await Change(id, false, "已禁用", "重启");
		}
		await Menu("capture-startup");
		await Check(host, true, "pending off");
		await Menu("close");
		await session.LeaveMemberSessionAndWorldAsync(token);
		await session.ActionAsync(host, "leave-world-intent", token);
		Require(await session.WaitWorldExitAsync(host, token), "host did not return to menu");
		await Restart();

		await Check(host, false, "restarted host");
		await Check(guest, true, "untouched guest");
		await Open("zh", "模组");
		var off = await Menu("find-" + (pinyin ? "拼音搜索" : "连锁合成"));
		Require(Has(off, "entries", ids[0]) && !Has(off, "editors", ids[0])
			&& Has(off, "websites", ids[0]) && !off.GetProperty("notices").TryGetProperty(ids[0], out _),
			"disabled row lost its metadata or retained a live editor");
		context.Read("disabled catalog", off);
		await Menu("capture-startup");
		await Menu("clear");
		await Open("en", "Mods");
		foreach (var id in ids)
		{
			await Change(id, true, "Enabled", "Restart");
		}
		await Menu("capture-startup");
		await Check(host, false, "pending on");
		await Menu("close");
		_ = await Locale(original);
		context.Note(await session.StartFreshRunAsync(token));
		await Check(host, false, "joined with different local mods");
		await Check(guest, true, "guest after joining");
		await session.LeaveMemberSessionAndWorldAsync(token);
		await session.ActionAsync(host, "leave-world-intent", token);
		Require(await session.WaitWorldExitAsync(host, token), "host did not leave second run");
		await Restart();
		await Check(host, true, "restored");
		context.Note(await session.StartFreshRunAsync(token));

		async Task Open(string language, string title)
		{
			await Locale(language);
			await Menu("open");
			await UntilAsync(() => Menu("read"), row => Flag(row, "ready"), "native tabs", token);
			await Menu("mods");
			var page = await UntilAsync(() => Menu("read"), row => Flag(row, "active") && Text(row, "tab") == title,
				"mod list " + language, token);
			Require(!page.GetProperty("startups").TryGetProperty("CasualtiesUnknownOnline", out _), "loader can disable itself");
		}

		async Task<JsonElement> Change(string id, bool keyboard, string label, string? restart)
		{
			await Menu((keyboard ? "submit-" : "switch-") + id);
			var result = await Menu("read");
			context.Read("toggle " + id, result);
			Require(Flag(result, "fits") && Text(result.GetProperty("startups"), id) == label, "toggle state or clipped text");
			var notice = result.GetProperty("notices");
			Require(restart == null ? !notice.TryGetProperty(id, out _) : Text(notice, id).Contains(restart, StringComparison.Ordinal),
				"restart reminder");
			return result;
		}

		async Task Restart()
		{
			using var owner = session.HostCrashChannel() ?? throw new AssertionException("requires --owned");
			var pid = HostCrashRestartCase.HostPid(context.PidsPath!);
			session.ClientExits?.Expect(pid);
			await owner.CloseAsync(pid, token);
			await session.RestartHostAsync(owner, token);
			Require(HostCrashRestartCase.HostPid(context.PidsPath!) != pid, "no new host");
		}

		async Task Check(string url, bool active, string label)
		{
			var info = await UntilAsync(() => State(url), row => Flag(row, "ready"), label, token);
			context.Read(label, info);
			Require(ids.All(id => Has(info, "active", id) == active)
				&& Flag(info, "recursive") == active && Flag(info, "pinyin") == (pinyin && active), label + " patch mismatch");
		}

		Task<JsonElement> State(string url) => fixture.ReadAsync(url, Name, token);
		Task<JsonElement> Menu(string action) => fixture.ReadAsync(host, "native-mod-settings", token, ("action", action));
		Task<JsonElement> Locale(string language) => fixture.ReadAsync(host, "online-window-review", token, ("language", language));
		static bool Has(JsonElement row, string key, string id) => row.GetProperty(key).EnumerateArray().Any(e => e.GetString() == id);
		static bool Flag(JsonElement row, string key) => row.TryGetProperty(key, out var flag) && flag.ValueKind == JsonValueKind.True;
	}
}
