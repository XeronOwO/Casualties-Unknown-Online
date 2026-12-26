using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class CartonPickupCase : AcceptanceCase
{
	public override string Name => "carton-pickup";

	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override Task PrepareWorldAsync(CaseContext context, CancellationToken cancellationToken) =>
		LayerStaging.EnsureTraderAsync(context, cancellationToken);

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var token = cancellationToken;
		await context.WaitForMemberBodyAsync(token);
		context.Read("cleared slots", await context.MemberRecipeAsync("empty-hands", token));
		await BodyMovement.PlaceAsync(context, true, token);
		await BodyMovement.PlaceAsync(context, false, token);

		var placement = await context.MemberRecipeAsync("trader-use", token, ("mode", "place"));
		RequireOk(placement, "move within trade range");
		var trader = await SourceAsync("locate", true);
		var stock = await SourceAsync("offer", false, trader);
		var purchase = await SourceAsync("buy", true, trader);
		if (stock.GetProperty("price").GetInt32() != purchase.GetProperty("price").GetInt32())
		{
			throw new AssertionException("The two peers saw different prices");
		}

		var bought = await HandAsync("held", "0", 0);
		await ExerciseAsync("purchase", bought, 0);

		var crate = await SourceAsync("crate", false);
		await SourceAsync("place", true, crate);
		var loose = await HandAsync("pickup", "0", 5);
		if (loose == bought)
		{
			throw new AssertionException("Picked up the purchased box again instead of the crate drop");
		}
		await ExerciseAsync("airdrop", loose, 5);

		async Task<JsonElement> SourceAsync(string mode, bool guest, JsonElement? at = null)
		{
			var args = new[] { ("mode", mode), ("x", at?.GetProperty("x").GetRawText() ?? "0"), ("y", at?.GetProperty("y").GetRawText() ?? "0") };
			var reply = guest ? await context.MemberRecipeAsync("carton-source", token, args) : await context.RecipeAsync("carton-source", token, args);
			context.Read(mode, reply);
			return RequireOk(reply, mode);
		}

		async Task<string> HandAsync(string mode, string id, int slot, bool guest = true)
		{
			var args = new[] { ("mode", mode), ("id", id), ("slot", slot.ToString(CultureInfo.InvariantCulture)) };
			var timer = Stopwatch.StartNew();
			do
			{
				var reply = guest ? await context.MemberRecipeAsync("carton-hand", token, args) : await context.RecipeAsync("carton-hand", token, args);
				var row = RequireOk(reply, mode);
				if (!row.GetProperty("ready").GetBoolean())
				{
					continue;
				}
				context.Read((guest ? "owner " : "observer ") + mode, row);
				if (mode is not ("free" or "drop" or "framed") && !Aligned(row))
				{
					throw new AssertionException($"Carton left slot {slot} during {mode}: {row}");
				}
				return row.GetProperty("id").GetString()!;
			}
			while (timer.Elapsed < TimeSpan.FromSeconds(6));
			throw new AssertionException($"Carton missing during {mode} in slot {slot} on {(guest ? "guest" : "host")}");
		}

		async Task ExerciseAsync(string source, string id, int firstSlot)
		{
			await HandAsync("late", id, firstSlot);
			if (firstSlot != 0)
			{
				await HandAsync("swap", id, 0);
			}
			await BodyMovement.PlaceAsync(context, true, token);
			// The camera follows a long move gradually. A world-space aim made while
			// it is still over the trader or crate can end up on the opposite side.
			await HandAsync("framed", id, 0);
			await CompareAsync(source + " before turn", 0);
			foreach (var right in new[] { true, false })
			{
				var phase = source + (right ? "-right" : "-left");
				await BodyMovement.FaceAndWalkAsync(context, true, right, phase, false, token);
				await CompareAsync(phase, 0);
			}
			await HandAsync("swap", id, 1);
			await CompareAsync(source + " changed hands", 1);
			await HandAsync("drop", id, 1);
			await HandAsync("free", id, 1, false);
			await HandAsync("free", id, 1);
			await HandAsync("pickup", id, 0);
			await CompareAsync(source + " recovered", 0);
			await HandAsync("drop", id, 0);
		}

		async Task CompareAsync(string phase, int slot)
		{
			var timer = Stopwatch.StartNew();
			JsonElement?[] views;
			do
			{
				views = await Task.WhenAll(context.MemberRecipeAsync("held-item-pose", token), context.RecipeAsync("held-item-pose", token));
				if (views[0] is { } owner && views[1] is { } observer && HeldItemPoseCase.Matches(owner, observer, "box")
					&& HeldItemPoseCase.Find(owner, "box", true) is { } local && HeldItemPoseCase.Find(observer, "box", false) is { } remote
					&& local.GetProperty("slot").GetInt32() == slot && Aligned(local) && Aligned(remote))
				{
					context.Read(phase + " owner", local);
					context.Read(phase + " observer", remote);
					return;
				}
			}
			while (timer.Elapsed < TimeSpan.FromSeconds(6));
			throw new AssertionException($"{phase} disagreed between owner {views[0]} and observer {views[1]}");
		}
	}

	private static JsonElement RequireOk(JsonElement? reply, string operation) =>
		reply is { } value && value.GetProperty("ok").GetBoolean() ? value : throw new AssertionException($"{operation} failed: {reply}");

	private static bool Aligned(JsonElement item) =>
		item.GetProperty("drawn").GetBoolean() && !item.GetProperty("simulated").GetBoolean()
		&& item.GetProperty("offset").GetDouble() < 0.01 && item.GetProperty("center").GetDouble() < 0.01
		&& Math.Abs(Math.IEEERemainder(item.GetProperty("angle").GetDouble() + 90, 360)) < 0.1;
}
