using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class MedicalStationCase : AcceptanceCase
{
	public override string Name => "medical-station";
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Position | CaseLeftovers.RequiresNewWorld;
	public override CaseCost Cost => CaseCost.NewWorld;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var x = 0f;
		var y = 0f;
		var origin = await Task.WhenAll(Read(false, "origin", token), Read(true, "origin", token));
		x = MathF.Floor(Number(origin[0], "x")) + 8.125f;
		y = MathF.Floor(Number(origin[0], "y")) + 4.125f;
		await Read(false, "stage", token);
		await Task.WhenAll(Wait(false, Ready, "host mount"), Wait(true, Ready, "guest mount"));
		try
		{
			await Task.WhenAll(Read(false, "witness", token), Read(true, "patient", token));
			await Wait(false, row => Number(row, "remoteBleed") > 15f && Number(row, "remoteSkin") < 55f, "host saw injury");
			await Read(true, "touch", token);
			var during = await Task.WhenAll(Wait(false, Beam, "witness beam"), Wait(true, Beam, "patient beam"));
			Require(during.All(row => Number(row, "hunger") < 62f && Number(row, "skin") < 55f), "treatment preceded the beam");
			await Read(false, "touch", token);
			// The host halves bleeding itself, but skin arrives in a report after the patient's native beam ends.
			await Wait(true, row => Finished(row) && Number(row, "hunger") is > 77f and < 82f && Number(row, "bleed") is > 6f and < 10f
				&& Number(row, "skin") is > 63f and < 69f, "patient after treatment");
			var witness = await Wait(false, row => Finished(row) && Number(row, "remoteBleed") is > 6f and < 10f
				&& Number(row, "remoteSkin") is > 63f and < 69f, "witness after treatment");
			Require(Number(witness, "hunger") < 62f && Number(witness, "skin") < 55f, "the nearby observer received a treatment");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await Task.WhenAll(Read(false, "release", cleanup.Token, origin[0]), Read(true, "release", cleanup.Token, origin[1]));
		}

		static bool Ready(JsonElement row) => row.GetProperty("ready").GetBoolean() && !row.GetProperty("spent").GetBoolean();
		static bool Beam(JsonElement row) => row.GetProperty("spent").GetBoolean() && row.GetProperty("beam").GetBoolean();
		static bool Finished(JsonElement row) => row.GetProperty("spent").GetBoolean() && !row.GetProperty("beam").GetBoolean();

		async Task<JsonElement> Wait(bool guest, Func<JsonElement, bool> predicate, string label)
		{
			var result = await UntilAsync(() => Read(guest, "read", token), predicate, label, token);
			context.Read(label, result);
			return result;
		}

		async Task<JsonElement> Read(bool guest, string mode, CancellationToken ct, JsonElement? restore = null)
		{
			var args = new[] { ("mode", mode), ("x", restore?.GetProperty("x").GetRawText() ?? x.ToString("R", CultureInfo.InvariantCulture)),
				("y", restore?.GetProperty("y").GetRawText() ?? y.ToString("R", CultureInfo.InvariantCulture)), ("guest", guest ? "0" : context.MemberId) };
			var result = guest ? await context.MemberRecipeAsync(Name, ct, args) : await context.RecipeAsync(Name, ct, args);
			return result is { } row && row.GetProperty("ok").GetBoolean() ? row : throw new AssertionException(mode + " failed " + result);
		}
	}
}
