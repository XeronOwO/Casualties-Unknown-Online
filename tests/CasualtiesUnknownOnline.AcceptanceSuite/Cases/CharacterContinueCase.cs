using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Both players choose another portrait at the menu before reclaiming their saved bodies.</summary>
internal sealed class CharacterContinueCase : AcceptanceCase
{
	public override string Name => "character-continue";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var before = await ReadBodiesAsync("before leaving");
		var host = before[0].GetProperty("charType").GetInt32();
		var member = before[1].GetProperty("charType").GetInt32();
		var slots = await ReadSlotsAsync("in world");
		context.Note(await SaveContinueCycle.LeaveWorldAsync(context, token));
		await session.LeaveMemberSessionAndWorldAsync(token);
		var menu = await ReadSlotsAsync("at menu", atMenu: true);
		if (!slots.SequenceEqual(menu))
		{
			throw new AssertionException("Returning to the menu changed the native save slots.");
		}

		var picks = await Task.WhenAll(PickAsync(session.HostUrl, host), PickAsync(session.MemberUrl, member));
		context.Read("host menu pick", picks[0]);
		context.Read("member menu pick", picks[1]);
		context.Note(await SaveContinueCycle.ContinueOnlyAsync(context, token, checkCharacterLock: true));
		context.Note(await session.EnsureMemberAsync(token));
		await Task.WhenAll(context.WaitForHostBodyAsync(token), context.WaitForMemberBodyAsync(token));
		var after = await ReadBodiesAsync("after rejoin");
		var restored = await ReadSlotsAsync("after rejoin");
		if (!slots.SequenceEqual(restored))
		{
			throw new AssertionException("Continue changed the native save slots.");
		}

		for (var i = 0; i < after.Length; i++)
		{
			var expected = before[i].GetProperty("charType").GetInt32();
			if (after[i].GetProperty("charType").GetInt32() != expected || after[i].GetProperty("selected").GetInt32() != expected)
			{
				throw new AssertionException($"Expected character {expected} on {(i == 0 ? "host" : "member")} after Continue. Got {after[i]}");
			}
		}

		async Task<JsonElement> PickAsync(string url, int original)
		{
			var other = original == 0 ? 1 : 0;
			var picked = await session.ActionAsync(url, "pick-character", token, ("-Argument", other.ToString(CultureInfo.InvariantCulture)));
			if (!picked.GetProperty("instance").GetBoolean() || picked.GetProperty("selected").GetInt32() != other)
			{
				throw new AssertionException($"Could not select character {other} at the menu. Got {picked}");
			}

			return picked;
		}

		async Task<string[]> ReadSlotsAsync(string stage, bool atMenu = false)
		{
			var pair = await Task.WhenAll(context.RecipeAsync("native-slots", token), context.MemberRecipeAsync("native-slots", token));
			context.Read("host slots " + stage, pair[0]);
			context.Read("member slots " + stage, pair[1]);
			if (pair.Any(row => row is not { } state || !state.GetProperty("ok").GetBoolean() || state.GetProperty("nativeFileSelected").GetBoolean()
				|| state.GetProperty("nativeRows").GetInt32() != 0 || state.GetProperty("atMenu").GetBoolean() != atMenu))
			{
				throw new AssertionException("A native slot was selected, listed or unavailable " + stage);
			}

			return [.. pair.Select(row => row!.Value.GetProperty("slots").GetRawText())];
		}

		async Task<JsonElement[]> ReadBodiesAsync(string stage)
		{
			var timer = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			JsonElement?[] pair;
			do
			{
				pair = await Task.WhenAll(context.RecipeAsync("character-read", token), context.MemberRecipeAsync("character-read", token));
				if (pair[0] is { } owner && pair[1] is { } guest && Matches(owner, guest) && Matches(guest, owner))
				{
					context.Read("host character " + stage, owner);
					context.Read("member character " + stage, guest);
					return [owner, guest];
				}
			} while (timer.Elapsed < TimeSpan.FromSeconds(10) && await tick.WaitForNextTickAsync(token));

			throw new AssertionException($"Character displays did not match the actual bodies. Host {pair[0]}, member {pair[1]}");
		}

		static bool Matches(JsonElement viewer, JsonElement peer) => peer.GetProperty("hasBody").GetBoolean()
			&& viewer.GetProperty("remoteCharTypes").GetString() == peer.GetProperty("charType").GetRawText();
	}
}
