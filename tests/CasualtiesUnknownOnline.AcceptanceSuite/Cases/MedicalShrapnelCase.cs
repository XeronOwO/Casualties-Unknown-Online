using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Slip without removing a piece, then lift all three using the native hand in both roles.</summary>
internal sealed class MedicalShrapnelCase : AcceptanceCase
{
	public override string Name => "medical-shrapnel";
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Position;
	public override CaseCost Cost => CaseCost.NewWorld;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		await session.EnsureMemberAsync(token);
		var guestId = await session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest");
		context.UseMember(guestId);
		await context.WaitForMemberBodyAsync(token);
		var host = session.HostUrl;
		var guest = session.MemberUrl;
		var hostId = (await session.ActionAsync(host, "state", token)).GetProperty("steamId").ToString();
		context.Note(await session.BringTheMemberBesideTheHostAsync(Name, token, allowCloseWithoutSight: false, requireMemberSight: true));
		await OperateAsync(host, guest, guestId, "slip");
		await OperateAsync(guest, host, hostId, "instant");

		async Task OperateAsync(string doctor, string patient, string target, string gesture)
		{
			var label = doctor == host ? "host" : "guest";
			await ReadAsync(doctor, "close-wound-view");
			var limb = "";
			for (var i = 0; i < 8; i++)
			{
				limb = i.ToString(CultureInfo.InvariantCulture);
				var probe = await LimbAsync(patient, "local");
				if (!Flag(probe, "hasShrapnel") && !Flag(probe, "dismembered") && !Flag(probe, "isHead")
					&& !Flag(probe, "isVital") && Value(probe, "skinHealth") >= 60f)
				{
					break;
				}

				limb = "";
			}

			Require(limb.Length > 0, "no healthy limb for " + label);
			var seeded = await ReadAsync(patient, "seed-shrapnel", ("limb", limb), ("count", "3"));
			context.Read(label + " patient before", seeded);
			if (patient == guest)
			{
				await UntilAsync("host record", () => LimbAsync(host, "saved"), row => Value(row, "shrapnel") == 3);
			}

			var chart = await ReadAsync(doctor, "medical-open", ("steamId", target), ("name", ""));
			Require(Flag(chart, "opened"), label + " failed to open the chart " + chart);
			try
			{
				await UntilAsync("chart", () => LimbAsync(doctor, "display"), row => Value(row, "shrapnel") == 3);
				var mark = AcceptanceLog.Mark(context.HostLogPath);
				var special = await ReadAsync(doctor, "remote-wound-special", ("mode", "special"), ("target", target), ("limb", limb));
				Require(Flag(special, "started"), label + " failed to start " + special);
				var ready = await UntilAsync("layout", () => HandAsync("read"), row => Flag(row, "ready") && Value(row, "count") == 3);
				var prefix = "[Shrapnel] session " + ready.GetProperty("operation") + " ";
				var slip = await HandAsync(gesture);
				context.Read(label + " " + gesture, slip);
				Require(!Flag(slip, "held") && Value(slip, "count") == 3 && Value(slip, "skinLoss") > 0 && Value(slip, "painGain") > 0,
					label + " native slip did not release a piece in place " + slip);
				await UntilAsync("patient after slip", () => LimbAsync(patient, "local"), row => Value(row, "shrapnel") == 3
					&& Value(row, "skinHealth") < Value(seeded, "skinHealth") && Value(row, "pain") > Value(seeded, "pain")
					&& Value(row, "bleedAmount") > Value(seeded, "bleedAmount"));
				for (var left = 2; left >= 0; left--)
				{
					var lift = await HandAsync("lift");
					Require(Value(lift, "count") == left, label + " native lift missed " + lift);
					await UntilAsync("patient left " + left, () => LimbAsync(patient, "local"), row => Value(row, "shrapnel") == left);
				}

				await UntilAsync("closed", () => HandAsync("read"), row => !Flag(row, "running") && Value(row, "operation") == 0);
				var completed = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, prefix + "terminal Completed", TimeSpan.FromSeconds(5), token);
				Require(completed != null && AcceptanceLog.Find(context.HostLogPath, mark, prefix + "break-grasp applied") != null,
					label + " missing slip or completion for " + prefix);
				var refused = "[MedicalOps] end refused for unknown/wrong operation " + ready.GetProperty("operation") + " from ";
				Require(AcceptanceLog.Count(context.HostLogPath, mark, prefix + "terminal ") == 1
					&& AcceptanceLog.Count(context.HostLogPath, mark, refused) == 0, label + " redundant end for " + prefix);
				context.Note(completed!);
			}
			finally
			{
				await ReadAsync(doctor, "close-wound-view");
			}

			Task<JsonElement> LimbAsync(string url, string source) => ReadAsync(url, "limb-read", ("source", source), ("limb", limb), ("target", target));
			Task<JsonElement> HandAsync(string mode) => ReadAsync(doctor, Name, ("mode", mode));
			async Task<JsonElement> UntilAsync(string step, Func<Task<JsonElement>> read, Func<JsonElement, bool> matches)
			{
				using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
				var clock = Stopwatch.StartNew();
				JsonElement row;
				do
				{
					row = await read();
					if (matches(row))
					{
						context.Read(label + " " + step, row);
						return row;
					}
				} while (clock.Elapsed < TimeSpan.FromSeconds(8) && await timer.WaitForNextTickAsync(token));
				throw new AssertionException($"{label} {step} did not settle {row}");
			}
		}

		async Task<JsonElement> ReadAsync(string url, string recipe, params (string Key, string Value)[] args)
		{
			var value = await session.RecipeAtAsync(url, recipe, args.ToDictionary(p => p.Key, p => p.Value), token);
			return value is { } row && Flag(row, "ok") ? row : throw new AssertionException(recipe + " failed " + value);
		}
	}

	private static bool Flag(JsonElement row, string key) => row.GetProperty(key).GetBoolean();
	private static float Value(JsonElement row, string key) => row.GetProperty(key).GetSingle();
	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
