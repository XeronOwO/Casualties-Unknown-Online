using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercise the displayed backpack with virtual input and restore the host's access rule.</summary>
internal sealed class RemoteInventoryFixture(CaseContext context) : IAsyncDisposable
{
	private string? _original;
	private string Host => context.Session.HostUrl;
	private string Guest => context.Session.MemberUrl;
	internal string HostId { get; private set; } = "";
	internal string GuestId => context.MemberId;

	internal async Task PrepareAsync(string name, CancellationToken token)
	{
		HostId = Text(await context.Session.ActionAsync(Host, "state", token), "steamId");
		context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest"));
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(name, token, allowCloseWithoutSight: false, requireMemberSight: true));
		// A previous case may have opened the game's console. The backpack can still
		// render underneath it, but the operator no longer owns the release.
		var closed = await Task.WhenAll(ReadAsync(Host, "console-close", token), ReadAsync(Guest, "console-close", token));
		if (closed.Any(side => side.GetProperty("wasActive").GetBoolean()))
		{
			context.Note($"Closed a previous console before dragging (host {Text(closed[0], "wasActive")}, guest {Text(closed[1], "wasActive")}).");
		}
		var rule = Text(await ReadAsync(Host, "host-rules-read", token), "remoteBackpackAccess");
		Require(rule is "allow" or "deny" or "unconscious_or_dead", "cannot read the backpack rule");
		_original = rule;
		await RuleAsync("allow", token);
	}

	public async ValueTask DisposeAsync()
	{
		if (_original == null)
		{
			return;
		}
		using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
		try
		{
			try
			{
				await Task.WhenAll(CloseAsync(Host), CloseAsync(Guest));
			}
			finally
			{
				using var restore = new CancellationTokenSource(TimeSpan.FromSeconds(15));
				await RuleAsync(_original, restore.Token);
			}
		}
		catch (OperationCanceledException timeout)
		{
			throw new DriverTimeoutException("The remote inventory fixture timed out closing the gesture or restoring the backpack rule.", timeout);
		}

		async Task CloseAsync(string url)
		{
			await ReadAsync(url, "sound-log", cleanup.Token, ("mode", "stop"), ("match", ""));
			await GestureAsync(url, "close", cleanup.Token);
			await ReadAsync(url, "virtual-input", cleanup.Token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0"));
		}
	}

	internal async Task ClearAsync(string url, CancellationToken token)
	{
		await ReadAsync(url, "close-wound-view", token);
		await ReadAsync(url, "clear-carried", token, ("slots", "6"));
	}

	internal async Task RuleAsync(string value, CancellationToken token)
	{
		var result = await ReadAsync(Host, "console-run", token, ("line", "/gamerule remoteBackpackAccess " + value));
		Require(result.GetProperty("accepted").GetBoolean(), "backpack rule refused " + result);
		await UntilAsync(() => ReadAsync(Host, "host-rules-read", token), s => Text(s, "remoteBackpackAccess") == value, "host backpack rule", token);
		await UntilAsync(() => ReadAsync(Guest, "host-rules-read", token), s => Text(s, "remoteBackpackAccess") == value, "backpack rule", token);
	}

	internal async Task<JsonElement> ReleaseAsync(string viewer, string slot, string target, string owner, string label, CancellationToken token,
		bool requireBag = false, bool coverSlot = false)
	{
		var state = await UntilAsync(() => GestureAsync(viewer, "list", token), s =>
			s.GetProperty("viewOpen").GetBoolean() && s.GetProperty("buttons").EnumerateArray().Any(IsTarget)
			&& (slot.StartsWith("local", StringComparison.Ordinal) || s.GetProperty("buttons").EnumerateArray().Any(b => Text(b, "itemId") == slot)),
			label + " missing displayed item", token);
		var index = Text(state.GetProperty("buttons").EnumerateArray().Single(IsTarget), "i");
		var result = await GestureAsync(viewer, coverSlot ? "covered-release" : "release", token, slot, index);
		context.Read(label, result);
		if (coverSlot || slot.StartsWith("local", StringComparison.Ordinal))
		{
			Require(Text(result, "gestureMode") == (coverSlot ? "OwnUi" : "DisplayedBackpack"),
				label + " unexpected UI during release " + result);
		}
		Require(Text(result, "calls") == "none" && Text(result, "castItemId") == target && Text(result, "castItemOwner") == owner
			&& (slot.StartsWith("local", StringComparison.Ordinal) || (Text(result, "itemId") == slot && Text(result, "itemOwner") == owner))
			&& (!requireBag || result.GetProperty("itemParentContainer").GetBoolean())
			&& result.GetProperty("castOverlaps").GetBoolean(), "release missed the displayed target " + result);
		return result;

		bool IsTarget(JsonElement button) => Text(button, "itemId") == target && Text(button, "itemOwner") == owner && button.GetProperty("active").GetBoolean();
	}

	internal Task<JsonElement> GestureAsync(string url, string mode, CancellationToken token, string item = "0", string cast = "-1", string owner = "auto") =>
		ReadAsync(url, "remote-gesture", token, ("mode", mode), ("owner", owner), ("item", item), ("cast", cast), ("moved", "1"), ("limb", "0"), ("frame", ""));

	internal async Task<JsonElement> ReadAsync(string url, string recipe, CancellationToken token, params (string Key, string Value)[] args)
	{
		var result = await context.Session.RecipeAtAsync(url, recipe, args.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal), token);
		return result is { } reading && Text(reading, "ok") == bool.TrueString ? reading : throw new AssertionException(recipe + " failed " + result);
	}

	internal static async Task<JsonElement> UntilAsync(Func<Task<JsonElement>> read, Func<JsonElement, bool> match, string label,
		CancellationToken token, int timeoutSeconds = 12)
	{
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(300));
		var clock = Stopwatch.StartNew();
		JsonElement last;
		do
		{
			last = await read();
			if (match(last))
			{
				return last;
			}
		} while (clock.Elapsed < TimeSpan.FromSeconds(timeoutSeconds) && await timer.WaitForNextTickAsync(token));
		throw new AssertionException(label + " did not settle " + last);
	}

	internal static float Number(JsonElement row, string key) => row.GetProperty(key).GetSingle();
	internal static string Text(JsonElement row, string key) => row.TryGetProperty(key, out var value) ? value.ToString() : "";
	internal static void Require(bool condition, string reason)
	{
		if (!condition)
		{
			throw new AssertionException(reason);
		}
	}
}
