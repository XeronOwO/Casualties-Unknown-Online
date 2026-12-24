using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Two guests exchange addressed lines. A subsequent public line must reach all three clients.</summary>
internal sealed class TwoMemberPrivateChatCase : TwoMemberCase
{
	public override string Name => "two-member-private-chat";

	protected override async Task RunWithSecondMemberAsync(CaseContext context, CancellationToken cancellationToken)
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
		await Send(context, session.MemberUrl, "", "", "/help", cancellationToken);
		var peer = await OverlayAsync(context, "recipient", "peer", "", b, cancellationToken, row => row.GetProperty("present").GetBoolean());
		var name = peer.GetProperty("name").GetString()!;
		var simpleName = name.Length > 1 && name.All(char.IsLetter);
		await Send(context, session.MemberUrl, "/tell ", simpleName ? name : b, first, cancellationToken);
		await Check(context, session.AltUrl, "first delivery", first, a, b, "console.chat.incoming", cancellationToken);
		await Send(context, session.AltUrl, "/w ", a, second, cancellationToken);
		await Check(context, session.MemberUrl, "return delivery", second, b, a, "console.chat.incoming", cancellationToken);
		await OverlayAsync(context, "private visible", "fade", second, control, cancellationToken,
			row => row.GetProperty("recent").GetBoolean() && row.GetProperty("alpha").GetDouble() == 1);
		await Send(context, session.MemberUrl, "", "", control, cancellationToken);

		await Check(context, session.HostUrl, "public host", control, a, "0", "console.chat.public", cancellationToken);
		await Check(context, session.AltUrl, "public second guest", control, a, "0", "console.chat.public", cancellationToken);
		await Check(context, session.MemberUrl, "public author", control, a, "0", "console.chat.self", cancellationToken);
		await Check(context, session.MemberUrl, "first echo", first, a, b, "console.chat.outgoing", cancellationToken);
		await Check(context, session.AltUrl, "return echo", second, b, a, "console.chat.outgoing", cancellationToken);
		await Check(context, session.HostUrl, "first hidden", first, a, b, "", cancellationToken);
		await Check(context, session.HostUrl, "return hidden", second, b, a, "", cancellationToken);
		await ReadHistoryAsync(context, second, control, cancellationToken);
		await CheckDisconnectAsync(context, a, b, "离线 " + tag, cancellationToken);
		var logs = await session.LogSinceAsync(session.AltUrl, mark, cancellationToken);
		context.Note($"Second guest recorded {logs.Warnings} warning(s) and {logs.Errors} error(s).");
		if (logs.Errors != 0)
		{
			throw new AssertionException("Second guest logged an error during chat. " + logs.FirstError);
		}
	}

	private static async Task CheckDisconnectAsync(CaseContext context, string author, string target, string body, CancellationToken token)
	{
		var session = context.Session;
		try
		{
			await session.ActionAsync(session.MemberUrl, "console-ui", token, ("-Text", $"/msg {target} {body}"));
			await session.ClearMemberSessionAsync(token, session.AltUrl);
			var members = await session.WaitForMemberRemovedAsync(target, token);
			if (members == null || !members.Contains(author) || members.Contains(target))
			{
				throw new AssertionException("Only the recipient should have left the session.");
			}

			await OverlayAsync(context, "recipient gone", "peer", "", target, token, row => !row.GetProperty("present").GetBoolean());
			var reply = await OverlayAsync(context, "offline refusal", "offline", body, target, token);
			if (!reply.GetProperty("refused").GetBoolean() || !reply.GetProperty("draft").GetBoolean())
			{
				throw new AssertionException("A disconnected recipient must leave the refused draft intact. " + reply);
			}
			await Check(context, session.MemberUrl, "no false echo", body, author, target, "", token);
			await Check(context, session.HostUrl, "no public fallback", body, author, target, "", token);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(6));
			await OverlayAsync(context, "close refused draft", "close", "", "", cleanup.Token);
		}
	}

	private static async Task ReadHistoryAsync(CaseContext context, string incoming, string sent, CancellationToken token)
	{
		var session = context.Session;
		await OverlayAsync(context, "private fading", "fade", incoming, sent, token,
			row => row.GetProperty("recent").GetBoolean() && row.GetProperty("alpha").GetDouble() is > 0.1 and < 0.8);
		await OverlayAsync(context, "private expired", "fade", incoming, sent, token,
			row => !row.GetProperty("recent").GetBoolean() && row.GetProperty("alpha").GetDouble() == 0);
		try
		{
			await session.ActionAsync(session.MemberUrl, "console-ui", token, ("-Text", "草稿 text"));
			var recall = await OverlayAsync(context, "recall", "recall", incoming, sent, token);
			if (!recall.GetProperty("recalled").GetBoolean() || !recall.GetProperty("command").GetBoolean() || !recall.GetProperty("restored").GetBoolean())
			{
				throw new AssertionException("Chat and command recall must both restore the draft and caret. " + recall);
			}

			var up = await OverlayAsync(context, "page up", "up", incoming, sent, token, row => row.GetProperty("measured").GetBoolean());
			var offset = up.GetProperty("offset").GetDouble();
			if (offset <= 0 || up.GetProperty("labelled").GetInt32() != 1 || up.GetProperty("unread").GetInt32() != 0)
			{
				throw new AssertionException("The expired private line should still be in scrollback. " + up);
			}

			var extra = "翻页时收到 " + sent;
			await Send(context, session.AltUrl, "", "", extra, token);
			var arrived = await OverlayAsync(context, "arrival while reading", "read", incoming, extra, token, row => row.GetProperty("arrived").GetBoolean());
			if (arrived.GetProperty("unread").GetInt32() != 1 || !arrived.GetProperty("draft").GetBoolean()
				|| Math.Abs(arrived.GetProperty("offset").GetDouble() - offset - arrived.GetProperty("lastHeight").GetDouble()) > 0.1)
			{
				throw new AssertionException("New chat moved the reader or changed the draft. " + arrived);
			}

			var down = await OverlayAsync(context, "latest", "down", incoming, extra, token);
			if (down.GetProperty("offset").GetDouble() != 0 || down.GetProperty("unread").GetInt32() != 0 || !down.GetProperty("draft").GetBoolean())
			{
				throw new AssertionException("Returning to the latest message must clear unread and preserve the draft. " + down);
			}
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(6));
			await OverlayAsync(context, "close draft", "close", incoming, sent, cleanup.Token);
		}
	}

	private static async Task<JsonElement> OverlayAsync(CaseContext context, string label, string mode, string incoming, string sent, CancellationToken token,
		Func<JsonElement, bool>? ready = null)
	{
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(300));
		var watch = Stopwatch.StartNew();
		JsonElement? reading;
		do
		{
			reading = await context.MemberRecipeAsync("chat-overlay", token, ("mode", mode), ("body", incoming), ("sent", sent));
			if (reading is not { } row || !row.GetProperty("ok").GetBoolean())
			{
				break;
			}

			if (ready == null || ready(row))
			{
				context.Read(label, row);
				return row;
			}
		} while (watch.Elapsed < TimeSpan.FromSeconds(16) && await timer.WaitForNextTickAsync(token));

		throw new AssertionException($"Chat overlay failed at {label}. Observed {reading}");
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
		var label = target.Length != 0 ? prefix.Trim() : body == "/help" ? "help" : url == context.Session.MemberUrl ? "public" : "second public";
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
			throw new AssertionException($"{label} did not complete, submit and close on a single Enter.");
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
