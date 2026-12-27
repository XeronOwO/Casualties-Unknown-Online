using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use the live host window and compare the rules in force on both sides.</summary>
internal sealed class RuleTemplateCase : AcceptanceCase
{
	public override string Name => "rule-templates";
	public override CaseLeftovers Leaves => CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var fixture = new RemoteInventoryFixture(context);
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		Require(!string.IsNullOrEmpty(context.SaveRoot), "requires disposable profiles");
		await context.WaitForCustodyAsync(token);
		var hostLanguage = Text(await Window(host, "read", token), "language");
		var guestLanguage = Text(await Window(guest, "read", token), "language");
		var original = await Rules(host);
		var sleep = original.GetProperty("allowSleepWhileRiding").GetBoolean();
		var revive = original.GetProperty("reviveFromTrader").GetBoolean();
		var rate = Number(original, "energyRecoveryRate");
		var alternate = rate == 2.5f ? 1.5f : 2.5f;
		var overflow = new HashSet<string>();
		var inputHints = 0;
		const string template = "Co-op";
		try
		{
			await Open(guest, "en");
			var member = await See(guest, "Only the host can edit these rules.");
			Require(!Has(member, "Rule templates"), "member sees a host action");
			await Open(guest, "zh");
			await Open(guest, "en");
			await Open(host, "en");
			await See(host, "Rule templates");
			await Click("admin.templates");
			await See(host, "No templates yet. Enter a name to save these rules.");
			var edit = await run.ActionAsync(host, "set-text", token, ("-Control", "admin.template_name"), ("-Text", template));
			Require(Text(edit, "applied") == "True", "template name was not accepted");
			await Click("admin.template_save");
			await See(host, "Saved “Co-op”.", "Review", "Replace", "Delete");
			await Click("admin.template_review.0");
			await See(host, "All rules match this session.");
			await Click("admin.template_cancel");
			await See(host, "Review");
			await Click("admin.template_delete.0");
			await See(host, "Delete this template and keep the current rules?");
			await Click("admin.template_cancel");
			await See(host, "Review");
			await run.CloseWindowAsync(host, token);

			await Set(!sleep, !revive, alternate, token);
			await CheckPair(!sleep, !revive, alternate);
			await Open(host, "en");
			await See(host, "Rule templates");
			await Click("admin.templates");
			await See(host, "Review");
			await Click("admin.template_review.0");
			await See(host, "Apply rules", "Rules that will change for everyone (3)");
			await run.CloseWindowAsync(host, token);
			await Open(host, "zh");
			await See(host, "规则模板");
			await Click("admin.templates");
			await See(host, "查看差异");
			await Click("admin.template_review.0");
			var preview = await See(host, "应用规则", "将对全员生效的改动（3 项）", "允许骑在队友背上小睡");
			Require(Labels(preview).Count(s => s.Contains('→')) == 3, "expected three rule comparisons");
			await CheckPair(!sleep, !revive, alternate);
			await Click("admin.template_apply");
			await See(host, "本局已应用“Co-op”。");
			await CheckPair(sleep, revive, rate);
			Require(Text(await Window(host, "read", token), "language") == "zh"
				&& Text(await Window(guest, "read", token), "language") == "en", "language overwritten");

			await Set(!sleep, !revive, alternate, token);
			await CheckPair(!sleep, !revive, alternate);
			await Click("admin.template_update.0");
			await See(host, "用当前联机规则覆盖这套模板？");
			await Click("admin.template_confirm");
			await See(host, "已保存“Co-op”。");
			await Click("admin.template_review.0");
			await See(host, "所有规则都与当前设置相同。");
			await Click("admin.template_cancel");
			await See(host, "删除");
			await Click("admin.template_delete.0");
			await See(host, "删除这套模板？当前联机规则将保持不变。");
			await Click("admin.template_confirm");
			await See(host, "已删除“Co-op”。");
			await CheckPair(!sleep, !revive, alternate);
			await Click("admin.template_back");
			await See(host, "规则模板");
			await Click("tab.preferences");
			var prefs = await See(host, "多人游戏偏好");
			Require(!Has(prefs, "配置模板") && !Has(prefs, "规则模板"), "templates in personal settings");
			Require(inputHints == 0, $"clipped input hints in rule templates: {inputHints}");
			Require(overflow.Count == 0, "clipped text in rule templates " + string.Join(" | ", overflow));
			context.Note("Member read only. Saved and reopened across languages, previewed three changes, applied, replaced and deleted.");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(18));
			await run.CloseWindowAsync(host, cleanup.Token);
			await run.CloseWindowAsync(guest, cleanup.Token);
			await Set(sleep, revive, rate, cleanup.Token);
			await Window(host, hostLanguage, cleanup.Token);
			await Window(guest, guestLanguage, cleanup.Token);
		}

		Task<JsonElement> Window(string url, string language, CancellationToken ct) =>
			fixture.ReadAsync(url, "online-window-review", ct, ("language", language));

		Task<JsonElement> Rules(string url) => fixture.ReadAsync(url, "host-rules-read", token);

		async Task Open(string url, string language)
		{
			await Window(url, language, token);
			await run.ActionAsync(url, "open-window", token);
			await UntilAsync(() => Window(url, "read", token), s => Text(s, "visible") == "True" && Text(s, "language") == language, "window", token);
			await run.ActionAsync(url, "click", token, ("-Control", "tab.admin"));
			var page = await UntilAsync(() => Window(url, "read", token),
				s => Number(s, "displayedRules") > 0 && Number(s, "displayedRules") == Number(s, "expectedRules"),
				"active rules in Admin", token);
			Require(!page.GetProperty("retired").GetBoolean(), "inactive option in Admin");
			context.Note($"{(url == host ? "host" : "guest")} {language} showed {Number(page, "displayedRules")} active rules");
		}

		async Task Click(string id)
		{
			var answer = await run.ActionAsync(host, "click", token, ("-Control", id));
			Require(Text(answer, "applied") == "True", "inactive control " + id);
		}

		async Task<JsonElement> See(string url, params string[] expected)
		{
			var screen = await UntilAsync(() => Window(url, "read", token), s => expected.All(label => Has(s, label)), expected[0], token);
			var first = Number(screen, "frame");
			screen = await UntilAsync(() => Window(url, "read", token), s => Number(s, "frame") > first
				&& Text(s, "complete") == "True" && expected.All(label => Has(s, label)), "stable " + expected[0], token);
			var clipped = screen.GetProperty("clippedPage").EnumerateArray().Select(label => label.GetString()).ToArray();
			var inside = expected[0] is not ("Rule templates" or "规则模板" or "Only the host can edit these rules." or "多人游戏偏好");
			if (inside)
			{
				inputHints += (int)Number(screen, "inputHints");
			}

			foreach (var text in clipped)
			{
				if (text is not null && (inside || expected.Contains(text.Split('|').Last())))
				{
					overflow.Add(text);
				}
			}

			context.Note(Text(screen, "language") + " " + expected[0]);
			return screen;
		}

		async Task Set(bool riding, bool trader, float energy, CancellationToken ct)
		{
			await Write("allowSleepWhileRiding", riding ? "true" : "false");
			await Write("reviveFromTrader", trader ? "true" : "false");
			await Write("energyRecoveryRate", energy.ToString("R", CultureInfo.InvariantCulture));

			async Task Write(string rule, string value)
			{
				var result = await fixture.ReadAsync(host, "console-run", ct, ("line", "/gamerule " + rule + " " + value));
				Require(result.GetProperty("accepted").GetBoolean(), "rule refused " + rule);
			}
		}

		async Task CheckPair(bool riding, bool trader, float energy)
		{
			await Task.WhenAll(new[] { host, guest }.Select(url => UntilAsync(() => Rules(url),
				s => s.GetProperty("allowSleepWhileRiding").GetBoolean() == riding && s.GetProperty("reviveFromTrader").GetBoolean() == trader
					&& Math.Abs(Number(s, "energyRecoveryRate") - energy) < 0.0001f, "rule propagation", token)));
			context.Note($"both riding={riding}, trader={trader}, recovery={energy}");
		}
	}

	private static IEnumerable<string> Labels(JsonElement view) =>
		view.GetProperty("page").EnumerateArray().Select(text => text.GetString() ?? "");

	private static bool Has(JsonElement view, string label) => Labels(view).Contains(label);
}
