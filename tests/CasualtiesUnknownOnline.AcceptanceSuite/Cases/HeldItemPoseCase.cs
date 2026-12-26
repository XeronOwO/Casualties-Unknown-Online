using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Compare the actual items in the player's hands with the peer's materialized slots.</summary>
internal sealed class HeldItemPoseCase : AcceptanceCase
{
	public override string Name => "held-item-pose";

	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		var empty = await context.MemberRecipeAsync("empty-hands", cancellationToken).ConfigureAwait(false);
		context.Read("cleared fixture slots", empty);
		foreach (var id in new[] { "foliage", "paincream" })
		{
			var item = await context.MemberRecipeAsync("item-provide", cancellationToken,
				("mode", "create"), ("type", id)).ConfigureAwait(false);
			context.Read("equipped " + id, item);
			if (item is not { } result || !result.GetProperty("ok").GetBoolean())
			{
				throw new AssertionException($"Native pickup failed for {id}: {item}");
			}
		}

		await BodyMovement.PlaceAsync(context, true, cancellationToken).ConfigureAwait(false);

		await CompareHandsAsync(context, "before turn", cancellationToken).ConfigureAwait(false);
		foreach (var right in new[] { true, false })
		{
			var phase = right ? "hands-right" : "hands-left";
			await BodyMovement.FaceAndWalkAsync(context, true, right, phase, false, cancellationToken).ConfigureAwait(false);
			await CompareHandsAsync(context, phase, cancellationToken).ConfigureAwait(false);
		}
	}

	private static async Task CompareHandsAsync(CaseContext context, string phase, CancellationToken token)
	{
		var timer = Stopwatch.StartNew();
		JsonElement?[] views;
		do
		{
			views = await Task.WhenAll(
				context.MemberRecipeAsync("held-item-pose", token),
				context.RecipeAsync("held-item-pose", token)).ConfigureAwait(false);
			if (views[0] is { } owner && views[1] is { } viewer
				&& Matches(owner, viewer, "foliage") && Matches(owner, viewer, "paincream"))
			{
				context.Read(phase + " owner", owner);
				context.Read(phase + " observer", viewer);
				return;
			}
		}
		while (timer.Elapsed < TimeSpan.FromSeconds(6));

		throw new AssertionException($"{phase} disagreed between owner {views[0]} and observer {views[1]}");
	}

	internal static bool Matches(JsonElement owner, JsonElement viewer, string id)
	{
		var local = Find(owner, id, true);
		var remote = Find(viewer, id, false);
		if (local is not { } held || remote is not { } clone)
		{
			return false;
		}

		var rotation = held.GetProperty("angle").GetDouble() - clone.GetProperty("angle").GetDouble();
		return held.GetProperty("slot").GetInt32() == clone.GetProperty("slot").GetInt32()
			&& Math.Abs(Math.IEEERemainder(rotation, 360)) < 0.1
			&& Attached(held) && Attached(clone);
	}

	internal static JsonElement? Find(JsonElement view, string id, bool local)
	{
		var items = view.GetProperty("items").EnumerateArray().Where(item =>
			item.GetProperty("self").GetBoolean() == local && item.GetProperty("id").GetString() == id).ToArray();
		return items.Length == 1 ? items[0] : null;
	}

	private static bool Attached(JsonElement item)
	{
		return item.GetProperty("own").GetBoolean()
			&& item.GetProperty("offset").GetDouble() < 0.01
			&& Math.Abs(item.GetProperty("scale").GetDouble() - 1) < 0.01;
	}
}
