using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>The six native switches, the owner's real Observer and the character that survives a return.</summary>
internal sealed class NativeChallengesCase(string name) : AcceptanceCase
{
	private static readonly string[] Keys = ["permanentaddiction", "mindwiped", "zeroskills", "blind", "amputee", "immortalsnail"];

	public override string Name => name;
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var member = "0";
		if (Name == "native-challenges")
		{
			for (var index = 0; index < 5; index++)
			{
				await StartAsync(Keys[index]);
				var mask = new string('0', 6).Remove(index, 1).Insert(index, "1");
				await PairAsync(Keys[index], row => Initial(row, mask) && Number(row, "images") == 0 && !Flag(row, "active"));
			}
			return;
		}

		if (Name == "native-pursuit")
		{
			await StartAsync(Keys[5]);
			await PairAsync("chasing", row => Initial(row, "000001") && Visible(row));
			var tested = await BothAsync("test", "test");
			Check(tested.All(row => Flag(row, "paused") && Flag(row, "hidden")), "unconscious pause or force-walk suppression");
			await PairAsync("distant", row => Visible(row) && Number(row, "distance") > 30 && Number(row, "elapsed") >= 6);
			await BothAsync("left", "right");
			// The previous, distant sample is also more than seven units away.
			// Require the other client's actual side before capturing either view.
			await PairAsync("separated", row => Visible(row) && Number(row, "gap") is > 7 and < 15
				&& Number(row, "distance") < 8 && Number(row, "otherSide") > 3);
			await BothAsync("apart", "apart");
			await BothAsync("top", "top");
			await PairAsync("together", row => Visible(row) && Number(row, "gap") < 1);
			await BothAsync("overlap", "overlap");
			var caught = await BothAsync("away", "hit");
			Check(Number(caught[1], "missing") > 0 && !Flag(caught[1], "conscious") && Number(caught[1], "distance") > 70,
				"native catch failed to sever an exposed limb");
			await UntilAsync(false, "guest injury recorded", row => Number(row, "guestMissing") == Number(caught[1], "missing")
				&& Number(row, "missing") == 0 && Flag(row, "conscious"));
			await session.LeaveMemberSessionAndWorldAsync(token);
			await UntilAsync(false, "departed", row => Number(row, "images") == 0);
			context.Note(await session.EnsureMemberAsync(token));
			await IdentifyAsync();
			await UntilAsync(true, "injury after reconnect", row => Number(row, "missing") == Number(caught[1], "missing") && Visible(row));
			await UntilAsync(false, "returning pursuer", Visible);
			await BothAsync("hit", "away");
			await UntilAsync(false, "host caught independently", row => Number(row, "missing") > 0 && Number(row, "guestMissing") == Number(caught[1], "missing"));
			return;
		}

		Check(context.SaveRoot != null, "isolated saves required");
		await session.LeaveMemberSessionAndWorldAsync(token);
		var state = await session.ActionAsync(session.HostUrl, "state", token);
		if (Flag(state, "inWorld"))
		{
			await SaveContinueCycle.LeaveWorldAsync(context, token);
		}
		context.Note(await session.EnsureHostSessionAsync(token));
		context.Note(await session.StartHostRunAsync(token, "normal", string.Join(',', Keys)));
		await UntilAsync(false, "opening host", row => Initial(row, "111111"));
		await ReadAsync(false, "away");
		await ReadAsync(false, "progress");
		await session.CloseWindowAsync(session.HostUrl, token);
		var descent = await context.RecipeAsync("stage-layer-descent", token, ("depth", "0"));
		Check(Flag(descent, "ok"), "descent " + descent);
		await UntilAsync(false, "preserved host", row => Number(row, "depth") == 1 && Flag(row, "progress") && Number(row, "doses") == 1, 65);
		await ReadAsync(false, "away");
		var door = await ReadAsync(false, "shuttle");
		context.Read("door before late entry", door);
		var checkDoor = Flag(door, "shuttle") || Flag(door, "stagedShuttle");
		context.Note(await session.EnsureMemberAsync(token));
		await IdentifyAsync();
		await UntilAsync(true, "fresh guest below opening", row => Number(row, "depth") == 1 && Initial(row, "111111") && Visible(row));
		await UntilAsync(false, "late pursuer", Visible);
		await BothAsync("away", "away");
		await ReadAsync(true, "progress");
		await UntilAsync(false, "guest advancement", row => Flag(row, "guestProgress") && Number(row, "totalDoses") >= 2);
		var supplies = await ReadAsync(false, "read");
		var strike = await BothAsync("read", "hit");
		Check(Flag(strike[1], "injury") && Number(strike[1], "bleed") >= 60 && !Flag(strike[1], "conscious")
			&& Number(strike[1], "missing") == 0, "the native peg branch did not wound the head and torso");
		await UntilAsync(false, "host accepted severe injury", row => Flag(row, "guestInjured") && !Flag(row, "injury"));
		// Losing consciousness drops the starter dose from the guest's hand. It must
		// remain in the world on Continue, without another grant to the returning body.
		var loose = Number(supplies, "looseDoses") + 1;
		var total = Number(supplies, "totalDoses");
		await UntilAsync(false, "dropped dose", row => Number(row, "looseDoses") == loose && Number(row, "totalDoses") == total);
		await UntilAsync(true, "empty hand", row => Number(row, "doses") == 0 && Flag(row, "injury"));
		context.Note(await SaveContinueCycle.ContinueWithMemberAtMenuAsync(context, token));
		await UntilAsync(false, "continued host", row => Flag(row, "progress") && !Flag(row, "injury"));
		await ReadAsync(false, "away");
		context.Note(await session.EnsureMemberAsync(token));
		await IdentifyAsync();
		await PairAsync("continued", row => Number(row, "depth") == 1 && Flag(row, "progress") && Visible(row));
		await UntilAsync(true, "restored injury", row => Flag(row, "injury") && Number(row, "doses") == 0);
		if (checkDoor)
		{
			await UntilAsync(false, "preserved door opening", row => Flag(row, "shuttle"));
		}
		await UntilAsync(false, "preserved supplies", row => Number(row, "doses") == 1
			&& Number(row, "looseDoses") == loose && Number(row, "totalDoses") == total);

		async Task StartAsync(string setting)
		{
			context.Note(await session.StartFreshRunAsync(token, "normal", setting));
			await IdentifyAsync();
		}

		async Task IdentifyAsync()
		{
			member = await session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing member");
			context.UseMember(member);
			await Task.WhenAll(session.CloseWindowAsync(session.HostUrl, token), session.CloseWindowAsync(session.MemberUrl, token));
		}

		async Task<JsonElement> ReadAsync(bool guest, string mode)
		{
			var args = new[] { ("mode", mode), ("member", guest ? "0" : member) };
			var reply = guest ? await context.MemberRecipeAsync("native-challenges", token, args)
				: await context.RecipeAsync("native-challenges", token, args);
			return reply ?? throw new AssertionException("no challenge reading for " + mode);
		}

		async Task<JsonElement[]> BothAsync(string hostAction, string guestAction)
		{
			var rows = await Task.WhenAll(ReadAsync(false, hostAction), ReadAsync(true, guestAction));
			context.Read("host " + hostAction, rows[0]);
			context.Read("guest " + guestAction, rows[1]);
			Check(rows.All(row => Flag(row, "ok")), $"cannot stage {hostAction}/{guestAction}: {rows[0]} / {rows[1]}");
			return rows;
		}

		Task PairAsync(string label, Func<JsonElement, bool> ready) =>
			Task.WhenAll(UntilAsync(false, label, ready), UntilAsync(true, label, ready));

		async Task UntilAsync(bool guest, string label, Func<JsonElement, bool> ready, int seconds = 16)
		{
			var key = (guest ? "guest " : "host ") + label;
			var watch = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
			JsonElement row;
			do
			{
				row = await ReadAsync(guest, "read");
				if (Flag(row, "ok") && ready(row))
				{
					context.Read(key, row);
					return;
				}
			} while (watch.Elapsed.TotalSeconds < seconds && await tick.WaitForNextTickAsync(token));
			throw new AssertionException($"{key} did not converge: {row}");
		}
	}

	private static bool Initial(JsonElement row, string mask) =>
		Flag(row, "start") && row.GetProperty("mask").GetString() == mask;

	private static bool Visible(JsonElement row) =>
		Flag(row, "active") && Flag(row, "visible") && Flag(row, "visual") && Number(row, "images") == 1;

	private static bool Flag(JsonElement? row, string key) => row is { ValueKind: JsonValueKind.Object } data
		&& data.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;

	private static float Number(JsonElement row, string key) => row.GetProperty(key).GetSingle();

	private static void Check(bool passed, string message)
	{
		if (!passed)
		{
			throw new AssertionException(message);
		}
	}
}
