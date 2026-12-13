using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Two guests exchange addressed lines. A subsequent public line must reach all three clients.</summary>
internal sealed class TwoMemberPrivateChatCase : AcceptanceCase
{
	public override string Name => "two-member-private-chat";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var session = context.Session;
		await session.EnsureMemberAsync(cancellationToken);
		var mark = await session.LogOffsetAsync(session.AltUrl, cancellationToken);
		context.Note(await session.EnsureSecondMemberAsync(cancellationToken));
		var a = await GuestId(session, session.MemberUrl, cancellationToken);
		var b = await GuestId(session, session.AltUrl, cancellationToken);
		var members = await session.ReadMembersAsync(cancellationToken);
		if (a == b || !members.Contains(a) || !members.Contains(b))
		{
			throw new AssertionException("The host must see both distinct guests before the chat check.");
		}

		var tag = Guid.NewGuid().ToString("N");
		var first = "你好   \"one\" " + tag;
		var second = "收到   \"two\" " + tag;
		var control = "public " + tag;
		await Send(context, session.MemberUrl, "/tell ", b, first, cancellationToken);
		await Check(context, session.AltUrl, "first delivery", first, a, b, "console.chat.incoming", cancellationToken);
		await Send(context, session.AltUrl, "/w ", a, second, cancellationToken);
		await Check(context, session.MemberUrl, "return delivery", second, b, a, "console.chat.incoming", cancellationToken);
		await Send(context, session.MemberUrl, "", "", control, cancellationToken);

		await Check(context, session.HostUrl, "public host", control, a, "0", "console.chat.public", cancellationToken);
		await Check(context, session.AltUrl, "public second guest", control, a, "0", "console.chat.public", cancellationToken);
		await Check(context, session.MemberUrl, "public author", control, a, "0", "console.chat.self", cancellationToken);
		await Check(context, session.MemberUrl, "first echo", first, a, b, "console.chat.outgoing", cancellationToken);
		await Check(context, session.AltUrl, "return echo", second, b, a, "console.chat.outgoing", cancellationToken);
		await Check(context, session.HostUrl, "first hidden", first, a, b, "", cancellationToken);
		await Check(context, session.HostUrl, "return hidden", second, b, a, "", cancellationToken);
		var logs = await session.LogSinceAsync(session.AltUrl, mark, cancellationToken);
		context.Note($"Second guest recorded {logs.Warnings} warning(s) and {logs.Errors} error(s).");
		if (logs.Errors != 0)
		{
			throw new AssertionException("Second guest logged an error during chat. " + logs.FirstError);
		}
	}

	private static async Task<string> GuestId(SessionDriver session, string url, CancellationToken token)
	{
		var state = await session.ActionAsync(url, "state", token);
		var id = state.GetProperty("steamId").GetString();
		return ulong.TryParse(id, out var number) && number != 0 ? id! : throw new AssertionException("Guest has no session identity.");
	}

	private static async Task Send(CaseContext context, string url, string prefix, string target, string body, CancellationToken token)
	{
		// A late join can be known to the host before the sender's member list has caught up.
		var input = target.Length == 0 ? body : prefix + target[..^1];
		var label = target.Length == 0 ? "public" : prefix.Trim();
		var watch = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		do
		{
			var menu = await context.Session.ActionAsync(url, "console-ui", token, ("-Text", input));
			if (!menu.GetProperty("ok").GetBoolean() || !menu.GetProperty("opened").GetBoolean())
			{
				throw new AssertionException($"Could not open the console for {label}.");
			}

			if (target.Length == 0 || menu.GetProperty("suggestionList").GetString()!.Split('|').Contains(target))
			{
				break;
			}
		}
		while (watch.Elapsed < TimeSpan.FromSeconds(10) && await tick.WaitForNextTickAsync(token));

		var result = await context.Session.RecipeAtAsync(url, "chat-submit", new Dictionary<string, string>
		{
			["prefix"] = prefix,
			["target"] = target,
			["body"] = body,
		}, token);
		context.Read(label + " input", result);
		if (result is not { } receipt || !receipt.GetProperty("ok").GetBoolean() || !receipt.GetProperty("closed").GetBoolean())
		{
			throw new AssertionException($"{label} did not complete, submit and close on empty Enter.");
		}
	}

	private static async Task Check(CaseContext context, string url, string label, string body, string author, string recipient, string key, CancellationToken token)
	{
		var args = new Dictionary<string, string> { ["body"] = body, ["author"] = author, ["recipient"] = recipient, ["key"] = key };
		var watch = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		JsonElement? reading;
		do
		{
			reading = await context.Session.RecipeAtAsync(url, "chat-count", args, token);
			if (key.Length == 0 || reading is not { } value || !value.GetProperty("ok").GetBoolean() || value.GetProperty("matches").GetInt32() != 0)
			{
				break;
			}
		}
		while (watch.Elapsed < TimeSpan.FromSeconds(10) && await tick.WaitForNextTickAsync(token));

		context.Read(label, reading);
		if (reading is not { } result || !Matches(result, key))
		{
			throw new AssertionException($"Chat check failed for {label}. Observed {reading}");
		}
	}

	internal static bool Matches(JsonElement result, string key)
	{
		var expected = key.Length == 0 ? 0 : 1;
		return result.GetProperty("ok").GetBoolean()
			&& result.GetProperty("matches").GetInt32() == expected && result.GetProperty("routed").GetInt32() == expected
			&& result.GetProperty("visible").GetInt32() == expected && result.GetProperty("labelled").GetInt32() == expected
			&& result.GetProperty("recalled").GetInt32() == (key == "console.chat.self" ? 1 : 0);
	}
}
