using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Watch the receiver's open duffel without refreshing it between releases.</summary>
internal sealed class ContainerObserver(CaseContext context, RemoteInventoryFixture fixture, string url, string id, bool rejoin = false)
{
	private bool _active;

	internal string Url => url;
	internal string Id => id;

	internal async Task OpenAsync(string owner, string bag, CancellationToken token)
	{
		await UntilAsync(() => fixture.ReadAsync(url, "visibility-read", token, ("target", owner)),
			s => s.GetProperty("clear").GetBoolean(), "observer sight", token);
		_active = true;
		await fixture.ReadAsync(url, "virtual-input", token, ("mode", "move"), ("x", "920"), ("y", "500"), ("button", "0"));
		await fixture.GestureAsync(url, "open", token, owner: owner);
		await UntilAsync(() => fixture.GestureAsync(url, "list", token), s =>
			s.GetProperty("viewOpen").GetBoolean() && s.GetProperty("buttons").EnumerateArray().Any(button =>
				Text(button, "itemId") == bag && Text(button, "itemOwner") == owner && button.GetProperty("active").GetBoolean()),
			"visible recipient bag", token);
		await fixture.ReadAsync(url, "remote-bag-view", token, ("open", bag), ("ids", ""));
	}

	internal async Task BeforeReleaseAsync(CancellationToken token)
	{
		if (rejoin)
		{
			await CloseAsync(token);
			await context.Session.ClearMemberSessionAsync(token, url);
			var roster = await context.Session.WaitForMemberRemovedAsync(id, token);
			Require(roster is { Length: 1 } && roster[0] == fixture.GuestId, "observer still connected or wrong guest left");
			context.Note("observer left before release");
		}
	}

	internal async Task AfterReleaseAsync(string owner, string bag, CancellationToken token)
	{
		if (rejoin)
		{
			context.Note(await context.Session.EnsureSecondMemberAsync(token));
			Require(Text(await context.Session.ActionAsync(url, "state", token), "steamId") == id, "unexpected returning identity");
			await TwoMemberContainerTransferCase.PlaceGuestAsync(context.Session, fixture, token);
			await OpenAsync(owner, bag, token);
		}
	}

	internal async Task CheckAsync(string label, string from, string to, string source, string target, string[] remaining,
		string[] contents, CancellationToken token)
	{
		var ids = string.Join(',', new[] { source, target }.Concat(remaining).Concat(contents));
		var state = await UntilAsync(() => fixture.ReadAsync(url, "remote-bag-view", token, ("open", ""), ("ids", ids)),
			s => Matches(s, from, to, source, target, remaining, contents), label + " observer panel", token);
		context.Read(label + " observer panel", state);
	}

	internal async Task CloseAsync(CancellationToken token)
	{
		if (!_active)
		{
			return;
		}
		try
		{
			await fixture.GestureAsync(url, "close", token);
		}
		finally
		{
			await fixture.ReadAsync(url, "virtual-input", token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0"));
			_active = false;
		}
	}

	internal static bool Matches(JsonElement state, string from, string to, string source, string target, string[] remaining, string[] contents)
	{
		if (!state.GetProperty("open").GetBoolean() || Text(state, "panel") != target
			|| !state.GetProperty("buttons").EnumerateArray().Select(x => x.GetString()).SequenceEqual(contents))
		{
			return false;
		}

		var proxies = state.GetProperty("proxies").EnumerateArray().ToArray();
		return proxies.Length == remaining.Length + contents.Length + 2 && Has(source, from, "") && Has(target, to, "")
			&& remaining.All(id => Has(id, from, source)) && contents.All(id => Has(id, to, target));

		bool Has(string key, string owner, string parent) =>
			proxies.Any(p => Text(p, "id") == key && Text(p, "owner") == owner && Text(p, "parent") == parent);
	}
}
