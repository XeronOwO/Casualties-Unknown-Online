using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercise the real retail slot writer in a private directory on each client.</summary>
internal sealed class NativeSlotCase : AcceptanceCase
{
	public override string Name => "native-slots";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		if (string.IsNullOrEmpty(context.SaveRoot))
		{
			throw new AssertionException("native slots require an isolated acceptance root");
		}
		context.Note(await context.Session.StartFreshRunAsync(token, "paradise"));
		context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest"));
		await context.WaitForCustodyAsync(token);
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		try
		{
			var initial = await ReadAsync("stage", token);
			await new CharacterContinueCase().RunAsync(context, token);
			var restored = await ReadAsync("check", token);
			if (!initial.SequenceEqual(restored))
			{
				throw new AssertionException("native GUID slot identity or contents changed on Continue");
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			await ReadAsync("stop", cleanup.Token);
		}

		async Task DeclareAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", "native-slot-root"));
			if (!reply.GetProperty("declared").GetBoolean())
			{
				throw new AssertionException("failed to install the native slot probe " + reply);
			}
		}

		async Task<string[]> ReadAsync(string mode, CancellationToken ct)
		{
			var pair = await Task.WhenAll(context.RecipeAsync("native-slot-root", ct, ("mode", mode)),
				context.MemberRecipeAsync("native-slot-root", ct, ("mode", mode)));
			context.Read("host GUID slots " + mode, pair[0]);
			context.Read("guest GUID slots " + mode, pair[1]);
			if (pair.Any(row => row is not { ValueKind: JsonValueKind.Object } state || !state.GetProperty("ok").GetBoolean()))
			{
				throw new AssertionException($"GUID slot {mode} failed on host {pair[0]} or guest {pair[1]}");
			}
			return [.. pair.Select(row => row!.Value.GetProperty("hashes").GetRawText())];
		}
	}
}
