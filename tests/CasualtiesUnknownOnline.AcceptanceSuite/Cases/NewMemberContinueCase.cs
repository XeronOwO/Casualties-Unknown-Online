using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Continue a host-only save, then recover one lost member invitation and choose a new character.</summary>
internal sealed class NewMemberContinueCase : AcceptanceCase
{
	public override string Name => "new-member-continue";
	public override bool StartsOwnWorld => true;
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		context.Note(await session.EnsureHostSessionAsync(token).ConfigureAwait(false));
		await session.LeaveMemberSessionAndWorldAsync(token).ConfigureAwait(false);
		var menuMark = AcceptanceLog.Mark(context.HostLogPath);
		context.Note(await session.EnsureMemberSessionAsync(token).ConfigureAwait(false));
		var menu = await session.ActionAsync(session.MemberUrl, "state", token).ConfigureAwait(false);
		context.Read("guest joined at menu", menu);
		Require(!menu.GetProperty("inWorld").GetBoolean() && !menu.GetProperty("guestEntryPending").GetBoolean(),
			"A guest started entry at the menu.");
		await session.LeaveMemberSessionAndWorldAsync(token).ConfigureAwait(false);
		const string request = "asked to be taken back in";
		Require(AcceptanceLog.Count(context.HostLogPath, menuMark, request) == 0, "Unexpected request while both players were at the menu.");

		context.Note(await session.StartHostRunAsync(token).ConfigureAwait(false));
		await context.WaitForHostBodyAsync(token).ConfigureAwait(false);
		var original = await context.RecipeAsync("character-read", token).ConfigureAwait(false);
		context.Read("host-only run", original);
		context.Note(await SaveContinueCycle.LeaveWorldAsync(context, token).ConfigureAwait(false));
		context.Note(await SaveContinueCycle.ContinueOnlyAsync(context, token).ConfigureAwait(false));
		await context.WaitForHostBodyAsync(token).ConfigureAwait(false);
		var continued = await context.RecipeAsync("character-read", token).ConfigureAwait(false);
		context.Read("host alone after Continue", continued);
		Require(Character(original) >= 0 && Character(original) == Character(continued), "The host's character changed on Continue.");

		var mark = AcceptanceLog.Mark(context.HostLogPath);
		var armed = await context.MemberRecipeAsync("world-invitation", token, ("mode", "arm")).ConfigureAwait(false);
		Require(armed?.GetProperty("remaining").GetInt32() == 1, "Could not stage the missing invitation.");
		try
		{
			context.Note(await session.EnsureMemberSessionAsync(token).ConfigureAwait(false));
			const int milky = 1;
			var pick = await CharacterChoiceCase.ConfirmMemberChoiceAsync(context, milky, token).ConfigureAwait(false);
			context.Read("new member picked Milky on Continue", pick);
			Require(pick?.GetProperty("confirmed").GetBoolean() == true && pick.Value.GetProperty("visible").GetBoolean()
				&& pick.Value.GetProperty("selected").GetInt32() == milky, "The guest without a saved character could not choose Milky.");
			await session.WaitForMemberInCurrentRunAsync(token).ConfigureAwait(false);
			await context.WaitForMemberBodyAsync(token).ConfigureAwait(false);
			var joined = await context.MemberRecipeAsync("character-read", token).ConfigureAwait(false);
			context.Read("new member after entry", joined);
			Require(Character(joined) == milky && joined?.GetProperty("selected").GetInt32() == milky, "Continue ignored the guest's selection.");

			var consumed = await context.MemberRecipeAsync("world-invitation", token, ("mode", "read")).ConfigureAwait(false);
			// A recovered entry can finish before the BepInEx log writer flushes the request.
			await AcceptanceLog.WaitAsync(context.HostLogPath, mark, request, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
			var requests = AcceptanceLog.Count(context.HostLogPath, mark, request);
			context.Note($"Host received {requests} request(s) after the missing invitation.");
			Require(consumed?.GetProperty("remaining").GetInt32() == 0 && requests is >= 1 and <= 12,
				"The guest did not recover via the bounded entry request.");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await context.MemberRecipeAsync("world-invitation", cleanup.Token, ("mode", "clear")).ConfigureAwait(false);
		}
	}

	private static int Character(JsonElement? state) => state?.GetProperty("charType").GetInt32() ?? -1;

	private static void Require(bool condition, string reason)
	{
		if (!condition)
		{
			throw new AssertionException(reason);
		}
	}
}
