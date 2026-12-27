using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class DesolateHoverCase : AcceptanceCase
{
	public override string Name => "desolate-hover";
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;
	public override CaseCost Cost => CaseCost.NewWorld;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var url = run.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Require(!string.IsNullOrEmpty(context.SaveRoot), "requires an owned isolated menu");
		await run.LeaveMemberSessionAndWorldAsync(token);
		await run.CloseWindowAsync(url, token);
		await run.DismissMemberContentWarningAsync(token);
		var language = Text(await Language("read", token), "language");
		try
		{
			var title = await fixture.ReadAsync(url, "intro-cover", token, ("mode", "dismiss"));
			Require(Flag(title, "playEnabled"), "the title menu is unavailable");
			await Pointer("move", Text(title, "playX"), Text(title, "playY"), token);
			await Pointer("press", Text(title, "playX"), Text(title, "playY"), token);
			await UntilAsync(() => Probe("save", "current", "desolate", token), r => Flag(r, "ready"), "difficulty menu", token);
			await Pointer("release", Text(title, "playX"), Text(title, "playY"), token);
			foreach (var pack in new[] { "EN", "zh-CN", "Orchid-29" })
			{
				var prepared = await Probe("load", pack, "desolate", token);
				foreach (var ui in new[] { "zh", "en" })
				{
					await Language(ui, token);
					var result = await Hover("desolate");
					Require(Number(result, "original") == Number(prepared, "original"), "native text changed during hover");
					context.Read(pack + " with " + ui, result);
					await Probe("switch", pack, "normal", token);
					await Hover("normal");
					await Probe("switch", pack, "desolate", token);
				}
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			await Pointer("release", "8", "8", cleanup.Token);
			await Pointer("uninstall", "8", "8", cleanup.Token);
			await Probe("restore", "current", "desolate", cleanup.Token);
			await Language(language, cleanup.Token);
		}

		Task<JsonElement> Language(string name, CancellationToken ct) =>
			fixture.ReadAsync(url, "online-window-review", ct, ("language", name));

		Task<JsonElement> Pointer(string mode, string x, string y, CancellationToken ct) =>
			fixture.ReadAsync(url, "virtual-input", ct, ("mode", mode), ("x", x), ("y", y), ("button", "0"));

		Task<JsonElement> Probe(string mode, string pack, string preset, CancellationToken ct) =>
			fixture.ReadAsync(url, Name, ct, ("mode", mode), ("pack", pack), ("preset", preset));

		async Task<JsonElement> Hover(string preset)
		{
			Task<JsonElement> Read() => Probe("read", "current", preset, token);
			var row = await Read();
			Require(Flag(row, "resolved") && Flag(row, "stable") && Flag(row, "divider") && Number(row, "count") == 7,
				"unexpected preset, divider or localized tip " + row);
			await Pointer("move", Number(row, "x").ToString("0", CultureInfo.InvariantCulture),
				Number(row, "y").ToString("0", CultureInfo.InvariantCulture), token);
			var shown = await UntilAsync(Read, r => Flag(r, "shown") && Flag(r, "expanded") && Number(r, "frame") > Number(row, "frame") + 4,
				preset + " hover", token);
			Require(Flag(shown, "fits") && Flag(shown, "stable") && Flag(shown, "resolved")
				&& (preset == "desolate" ? Number(shown, "red") > 0 : Number(shown, "extra") == 0),
				"unexpected text, style, overflow or settings " + shown);
			return shown;
		}
	}

	private static bool Flag(JsonElement result, string key) => Text(result, key) == bool.TrueString;
}
