using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class NoticeVisibilityCase : AcceptanceCase
{
	public override string Name => "notice-visibility";

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var host = context.Session.HostUrl;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForHostBodyAsync(token);
		await context.Session.CloseWindowAsync(host, token);
		var notice = "";
		try
		{
			var sent = await Act("notice");
			notice = Text(sent, "notice");
			Require(notice.Length > 0 && Flag(sent, "retained"), "expected a live help reply " + sent);
			await Observe("world", sent, s => !Flag(s, "covered"));
			await Observe("craft", await Act("craft"), s => Flag(s, "covered") && Flag(s, "craft") && Number(s, "scale") > 0.98f);
			await Observe("injuries", await Act("injury"), s => Flag(s, "covered") && Flag(s, "wound") && !Flag(s, "craft"));
			await Observe("return", await Act("play"), s => !Flag(s, "covered") && !Flag(s, "wound"));
			await context.Session.ActionAsync(host, "console-ui", token, ("-Text", "/"));
			await Observe("explicit chat", await Act("read"), s => Flag(s, "chat"));
		}
		finally
		{
			var end = await Act("reset");
			Require(!Flag(end, "covered") && !Flag(end, "chat"), "native or chat panel left open " + end);
		}

		Task<JsonElement> Act(string mode) => fixture.ReadAsync(host, Name, token, ("mode", mode));

		async Task Observe(string label, JsonElement transition, Func<JsonElement, bool> settled)
		{
			var frame = Number(transition, "frame");
			var reading = await UntilAsync(() => Act("read"), s => Number(s, "frame") > frame + 1 && settled(s), label, token);
			context.Read(label, reading);
			Require(Flag(reading, "retained") && Text(reading, "notice") == notice, label + " lost the live notice " + reading);
		}
	}

	private static bool Flag(JsonElement state, string key) => state.GetProperty(key).GetBoolean();
}
