using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Exercise the target switch with two real bodies and drop the new target from the room.</summary>
internal sealed class TwoMemberSpectatorCase : TwoMemberCase
{
	public override string Name => "two-member-spectator";
	public override CaseLeftovers Leaves => CaseLeftovers.Body;

	protected override async Task RunWithSecondMemberAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var fixture = new RemoteInventoryFixture(context);
		await session.EnsureMemberAsync(token);
		context.Note(await session.EnsureSecondMemberAsync(token));
		var alt = Text(await session.ActionAsync(session.AltUrl, "state", token), "steamId");
		var first = context.MemberId;
		Require(alt.Length > 0 && alt != first && alt != "0", "second teammate is absent");
		try
		{
			await session.CloseWindowAsync(host, token);
			await fixture.ReadAsync(host, "console-close", token);
			await TeammateBackpack.CheckOverlapAsync(context, first, alt, token);
			await fixture.ReadAsync(host, "sleep-wake-probe", token, ("mode", "forced"));
			await fixture.ReadAsync(host, "console-run", token, ("line", "/spectate @a[id=" + first + "]"));
			await Watch(first, "first teammate");
			await SpectatorRulesCase.ClickHudAsync(fixture, host, "Next", "下一位", token);
			await Watch(alt, "second teammate");
			context.Read("spectator row", await UntilAsync(() => fixture.ReadAsync(host, "spectator-read", token), row =>
			{
				var controls = row.GetProperty("controls").EnumerateObject()
					.Where(k => k.Name is "Previous" or "上一位" or "Next" or "下一位" or "Return" or "返回自身")
					.Select(k => k.Value[1].GetSingle()).ToArray();
				return controls.Length == 3 && controls.Max() - controls.Min() < 1f;
			}, "spectator actions share a line on the game canvas", token));
			await SpectatorRulesCase.ClickHudAsync(fixture, host, "Previous", "上一位", token);
			await Watch(first, "previous teammate");
			await SpectatorRulesCase.ClickHudAsync(fixture, host, "Next", "下一位", token);
			await Watch(alt, "before departure");
			await session.ClearMemberSessionAsync(token, session.AltUrl);
			await Watch("0", "left the room");
			await SpectatorRulesCase.ClickHudAsync(fixture, host, "Watch teammate", "观战队友", token);
			await Watch(first, "remaining teammate");
			context.Read("single target controls", await UntilAsync(() => fixture.ReadAsync(host, "spectator-read", token), row =>
			{
				var controls = row.GetProperty("controls").EnumerateObject().Select(k => k.Name).ToArray();
				return controls.Any(c => c is "Return" or "返回自身")
					&& !controls.Any(c => c is "Next" or "下一位" or "Previous" or "上一位");
			}, "one remaining target", token));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await fixture.ReadAsync(host, "sleep-wake-probe", cleanup.Token, ("mode", "awake"));
		}

		async Task Watch(string id, string label)
		{
			var reading = await UntilAsync(() => fixture.ReadAsync(host, "spectator-read", token),
				x => Text(x, "watching") == id && x.GetProperty("gateActive").GetBoolean() == (id != "0")
					&& x.GetProperty("woundBodyIsCamera").GetBoolean() == (id == "0")
				&& SpectatorRulesCase.WithinWorld(x), label, token);
			context.Read(label, reading);
			Require(!reading.GetProperty("free").GetBoolean() && !reading.GetProperty("command").GetBoolean(), "unexpected override");
		}
	}
}
