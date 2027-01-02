using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class NativeBlastsCase : AcceptanceCase
{
	public override string Name => "native-blasts";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		Task<JsonElement> Read(string peer, string mode = "read") => fixture.ReadAsync(peer, Name, token, ("mode", mode));

		await Read(host, "bag");
		var bag = await UntilAsync(() => Read(host), r => Text(r, "id") != "0", "bag registered", token);
		await UntilAsync(() => Read(guest, "near"), r => Text(r, "id") == Text(bag, "id"), "near bag", token);
		var quiet = await Read(guest, "normal");
		Require(Number(quiet, "hearing") < 1f, "normal input caused a blast");
		await Read(guest, "keypad");
		context.Read("host heard keypad", await UntilAsync(() => Read(host), Heard, "host hears keypad", token, 5));
		await Read(guest, "near");
		await Read(host, "expire");
		context.Read("member heard bag", await UntilAsync(() => Read(guest), Heard, "member hears bag", token, 5));

		static bool Heard(JsonElement row) => Number(row, "hearing") is > 20f and < 40f;
	}
}
