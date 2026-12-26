using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class WorldPaletteCase : AcceptanceCase
{
	public override string Name => "world-palette";

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var client = new RemoteInventoryFixture(context);
		var host = session.HostUrl;
		var guest = session.MemberUrl;
		await context.WaitForCustodyAsync(token);
		var original = await Read(host, token);
		var peer = await Read(guest, token);
		try
		{
			await client.ReadAsync(guest, "online-window-review", token, ("language", "en"));
			await Choose(host, 1, token);
			CheckSamples(context, "violet", await client.ReadAsync(host, "world-palette-samples", token));
			var unchanged = await Read(guest, token);
			Require(Number(unchanged, "choice") == Number(peer, "choice") && Number(unchanged, "passes") == Number(peer, "passes"),
				"host choice changed the other view " + unchanged);
			await Choose(guest, 2, token, checkLanguage: true);
			CheckSamples(context, "teal", await client.ReadAsync(guest, "world-palette-samples", token));
			await Choose(host, 0, token);
			Require(Number(await Read(guest, token), "choice") == 2, "turning off one view reset the other");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			try
			{
				await Task.WhenAll(Restore(host, original), Restore(guest, peer));
			}
			finally
			{
				await client.ReadAsync(guest, "online-window-review", cleanup.Token, ("language", Text(peer, "language")));
			}

			async Task Restore(string url, JsonElement initial)
			{
				await session.CloseWindowAsync(url, cleanup.Token);
				if (Number(await Read(url, cleanup.Token), "choice") != Number(initial, "choice"))
				{
					await Choose(url, (int)Number(initial, "choice"), cleanup.Token);
				}
			}
		}

		Task<JsonElement> Read(string url, CancellationToken ct, string action = "read", int index = 0) =>
			client.ReadAsync(url, Name, ct, ("action", action), ("choice", index.ToString(CultureInfo.InvariantCulture)));

		async Task Choose(string url, int index, CancellationToken ct, bool checkLanguage = false)
		{
			await session.ActionAsync(url, "open-window", ct);
			await session.ActionAsync(url, "click", ct, ("-Control", "tab.preferences"));
			var initial = await UntilAsync(() => Read(url, ct), row => Number(row, "selected") >= 0, "world colour control", ct);
			if (Number(initial, "selected") != index)
			{
				await Read(url, ct, "open", index);
				await UntilAsync(() => Read(url, ct), row => Flag(row, "expanded"), "world colour options", ct);
				await Read(url, ct, "choose", index);
			}

			var state = await UntilAsync(() => Read(url, ct), row =>
				Flag(row, "unavailable") || (Number(row, "choice") == index && Number(row, "selected") == index
				&& !Flag(row, "expanded") && Number(row, "passes") == (index == 0 ? 0 : 1) && Flag(row, "rendered") == (index != 0)),
				"world colour pass", ct);
			context.Read((url == host ? "host " : "guest ") + index, state);
			Require(!Flag(state, "unavailable") && !Flag(state, "clipped") && Flag(state, "saved"), "world colour choice " + state);
			Require(Flag(state, "paired"), "language must appear above colour vision " + state);
			if (checkLanguage)
			{
				Require(Text(state, "language") == "en", "changing colour vision changed the language");
				foreach (var language in new[] { "zh", "en" })
				{
					var position = (int)Number(state, language + "Index");
					await Read(url, ct, "language-open", position);
					await UntilAsync(() => Read(url, ct), row => Flag(row, "languageOpen"), "language options", ct);
					await Read(url, ct, "language-choose", position);
					var switched = await UntilAsync(() => Read(url, ct), row =>
						!Flag(row, "languageOpen") && Text(row, "language") == language && Number(row, "languageIndex") == position
						&& Flag(row, "paired") && !Flag(row, "clipped"), "new labels on the same page", ct);
					context.Read("guest language " + language, switched);
					Require(Number(switched, "choice") == index && Number(switched, "selected") == index
						&& Flag(switched, "rendered") && Flag(switched, "saved"), "language reset the colour map " + switched);
				}
			}
			await session.CloseWindowAsync(url, ct);
		}
	}

	private static bool Flag(JsonElement state, string key) => state.GetProperty(key).GetBoolean();

	private static void CheckSamples(CaseContext context, string name, JsonElement result)
	{
		context.Read(name, result);
		var samples = result.GetProperty("samples");
		Require(samples.GetArrayLength() == 16, "incomplete GPU sample");
		foreach (var sample in samples.EnumerateArray())
		{
			var rgb = sample.GetProperty("input").EnumerateArray().Select(v => v.GetDouble()).ToArray();
			var actual = sample.GetProperty("output").EnumerateArray().Select(v => v.GetDouble()).ToArray();
			var difference = actual.Zip(rgb, (a, b) => a - b).ToArray();
			var delta = 0.2126 * difference[0] + 0.7152 * difference[1] + 0.0722 * difference[2];
			const double tolerance = 0.0001;
			Require(Math.Abs(delta) < tolerance && actual.Min() >= rgb.Min() - tolerance && actual.Max() <= rgb.Max() + tolerance,
				"brightness or channel range changed " + sample);
		}

		var primary = samples[name == "violet" ? 2 : 3].GetProperty("output");
		Require(Math.Abs(primary[2].GetDouble() - (name == "violet" ? 0.5 : 0.75)) < 0.001, "wrong colour map " + primary);
	}
}
