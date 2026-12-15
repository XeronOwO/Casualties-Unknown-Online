using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Drive one native repair patch in each direction at the two sides of the sheet cutoff.</summary>
internal sealed class MedicalPeoCase : AcceptanceCase
{
	public override string Name => "medical-peo";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrEmpty(context.SaveRoot), "PEO repair needs isolated saves");
		context.Note(await context.Session.StartFreshRunAsync(token));
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var guestId = await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest");
		context.UseMember(guestId);
		var hostId = Text(await context.Session.ActionAsync(host, "state", token), "steamId");
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(Name, token, allowCloseWithoutSight: false, requireMemberSight: true));
		await RepairAsync(host, guest, guestId, "0.1175", true);
		await RepairAsync(guest, host, hostId, "0.12", false);

		async Task RepairAsync(string doctor, string patient, string target, string condition, bool consumed)
		{
			var limb = "-1";
			var stock = "0";
			var label = doctor == host ? "host" : "guest";
			await ReadAsync(doctor, "close-wound-view");
			await ReadAsync(doctor, "clear-carried", ("slots", "6"));
			var staged = await ProbeAsync(patient, "patient");
			limb = Text(staged, "limb");
			context.Read(label + " patient", staged);
			var sheet = await ProbeAsync(doctor, "sheet");
			stock = Text(sheet, "stock");
			Require(stock != "0", "sheet not registered " + sheet);
			var before = float.Parse(condition, CultureInfo.InvariantCulture);
			await WaitAsync("sheet", doctor, "read", row => Text(row, "kind") == "Carried" && Near(row, "condition", before) && Near(row, "material", before));
			var open = await ReadAsync(doctor, "medical-open", ("steamId", target), ("name", ""));
			Require(open.GetProperty("opened").GetBoolean(), "could not open chart " + open);
			await WaitAsync("chart", doctor, "chart", row => Near(row, "muscle", 70) && Near(row, "holes", 20));
			var release = await ReadAsync(doctor, "remote-medical-release", ("item", "titaniumsheet"), ("limb", limb));
			context.Read(label + " release", release);
			Require(Text(release, "calls") == "none" && Text(release, "limbLookingAt") == limb, "native release missed " + release);
			await WaitAsync("minigame", doctor, "read", row => Text(row, "operation") != "0" && Near(row, "patches", 1));
			var patched = await ProbeAsync(doctor, consumed ? "patch-small" : "patch-large");
			context.Read(label + " patch", patched);
			Require(Near(patched, "filled", 1) && Near(patched, "scale", consumed ? 0.75f : 1.5f)
				&& patched.GetProperty("missed").GetBoolean() && patched.GetProperty("snapped").GetBoolean(), "native snap mismatch " + patched);
			await Task.WhenAll(
				WaitAsync("operator result", doctor, "read", row => !row.GetProperty("running").GetBoolean() && Matches(row)
					&& row.GetProperty("held").GetBoolean() != consumed && (consumed || Near(row, "material", 0.0215f))),
				WaitAsync("patient result", patient, "read", row => Near(row, "muscle", 75) && Near(row, "holes", 20) && Matches(row)));
			await ReadAsync(doctor, "close-wound-view");

			bool Matches(JsonElement row) => consumed ? Text(row, "kind") == "Terminal" : Text(row, "kind") == "Carried" && Near(row, "condition", 0.0215f);
			Task<JsonElement> ProbeAsync(string url, string mode) => ReadAsync(url, Name, ("mode", mode), ("limb", limb), ("stock", stock), ("condition", condition));
			async Task WaitAsync(string step, string url, string mode, Func<JsonElement, bool> matches)
			{
				using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
				var clock = Stopwatch.StartNew();
				JsonElement row;
				do
				{
					row = await ProbeAsync(url, mode);
					if (matches(row))
					{
						context.Read(label + " " + step, row);
						return;
					}
				} while (clock.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token));
				throw new AssertionException($"{label} {step} did not settle {row}");
			}
		}

		async Task<JsonElement> ReadAsync(string url, string recipe, params (string Key, string Value)[] args)
		{
			var value = await context.Session.RecipeAtAsync(url, recipe, args.ToDictionary(p => p.Key, p => p.Value), token);
			return value is { } reading && reading.GetProperty("ok").GetBoolean() ? reading : throw new AssertionException(recipe + " failed " + value);
		}
	}

	private static bool Near(JsonElement row, string key, float target) => Math.Abs(row.GetProperty(key).GetSingle() - target) < 0.0001f;
	private static string Text(JsonElement row, string key) => row.GetProperty(key).ToString();
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
