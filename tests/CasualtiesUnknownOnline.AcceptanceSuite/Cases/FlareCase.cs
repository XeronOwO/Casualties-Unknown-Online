using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Activation must update the existing display proxy, including its sprite and light.</summary>
internal sealed class FlareCase : AcceptanceCase
{
	public override string Name => "flare";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.ClearBodyAsync(cancellationToken);
		var provided = await context.RecipeAsync("item-provide", cancellationToken, ("type", "flare"), ("mode", "create"));
		context.Read("host staged flare", provided);
		if (provided is not { } item || !item.GetProperty("ok").GetBoolean())
		{
			throw new AssertionException("Could not provide the native flare.");
		}

		var initial = await ReadPairAsync(false);
		var used = await context.RecipeAsync("item-use", cancellationToken, ("type", "flare"), ("aim-x", "0"), ("aim-y", "0"));
		context.Read("host uses carried flare", used);
		if (used is not { } action || !action.GetProperty("ok").GetBoolean() || !action.GetProperty("heldAfter").GetBoolean())
		{
			throw new AssertionException("The native use action did not leave a carried flare.");
		}

		var lit = await ReadPairAsync(true);
		for (var i = 0; i < lit.Length; i++)
		{
			if (initial[i].GetProperty("instance").GetInt32() != lit[i].GetProperty("instance").GetInt32()
				|| initial[i].GetProperty("id").GetString() != lit[i].GetProperty("id").GetString())
			{
				throw new AssertionException("The flare was replaced during activation.");
			}
		}

		async Task<JsonElement[]> ReadPairAsync(bool activated)
		{
			var timer = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
			JsonElement?[] pair;
			do
			{
				pair = await Task.WhenAll(context.RecipeAsync("flare-state", cancellationToken, ("side", "owner")),
					context.MemberRecipeAsync("flare-state", cancellationToken, ("side", "proxy")));
				if (pair[0] is { } owner && pair[1] is { } proxy && Ready(owner, activated) && Ready(proxy, activated)
					&& owner.GetProperty("id").GetString() == proxy.GetProperty("id").GetString()
					&& Math.Abs(owner.GetProperty("condition").GetDouble() - proxy.GetProperty("condition").GetDouble()) < 0.02)
				{
					context.Read($"host activated={activated}", owner);
					context.Read($"member activated={activated}", proxy);
					return [owner, proxy];
				}
			}
			while (timer.Elapsed < TimeSpan.FromSeconds(7) && await tick.WaitForNextTickAsync(cancellationToken));
			throw new AssertionException($"Flare activated={activated} did not converge. Host {pair[0]}, member {pair[1]}");
		}
	}

	private static bool Ready(JsonElement result, bool active) => result.GetProperty("ok").GetBoolean()
		&& result.GetProperty("id").GetString() is not (null or "" or "0")
		&& result.GetProperty("activated").GetBoolean() == active && result.GetProperty("open").GetBoolean() == active
		&& result.GetProperty("lit").GetBoolean() == active && result.GetProperty("decay").GetDouble() == (active ? 1 : 0)
		&& result.GetProperty("condition").GetDouble() > 0;
}
