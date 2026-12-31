using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class TwoMemberContainerTransferCase : TwoMemberCase
{
	public override string Name => "two-member-container-transfer";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position | CaseLeftovers.Rules;
	public override bool LeavesTheRunChanged => true;

	protected override async Task RunWithSecondMemberAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var guest = session.MemberUrl;
		var other = session.AltUrl;
		await session.EnsureMemberAsync(token);
		await using var fixture = new RemoteInventoryFixture(context);
		await fixture.PrepareAsync(Name, token);
		context.Note(await session.EnsureSecondMemberAsync(token));
		var id = Text(await session.ActionAsync(other, "state", token), "steamId");
		Require(id is not ("" or "0") && id != fixture.HostId && id != fixture.GuestId, "distinct second guest required");
		await PlaceGuestAsync(session, fixture, token);
		await UntilAsync(() => fixture.ReadAsync(guest, "visibility-read", token, ("target", id)),
			s => s.GetProperty("clear").GetBoolean(), "guest can see second guest", token);

		var transfer = new ContainerTransfer(context, fixture, token);
		context.Note("guest to second guest with host watching");
		await transfer.TransferAsync(guest, other, 0, 2, new ContainerObserver(context, fixture, host, fixture.HostId));
		context.Note("guest to host with second guest watching");
		await transfer.TransferAsync(guest, host, 4, 1, new ContainerObserver(context, fixture, other, id));
		context.Note("host to guest while the second guest is away");
		await transfer.TransferAsync(host, guest, 0, 2, new ContainerObserver(context, fixture, other, id, rejoin: true));
	}

	internal static async Task PlaceGuestAsync(SessionDriver session, RemoteInventoryFixture fixture, CancellationToken token)
	{
		await session.CloseWindowAsync(session.AltUrl, token);
		await fixture.ReadAsync(session.AltUrl, "console-close", token);
		var body = (await fixture.ReadAsync(session.HostUrl, "body-read", token)).GetProperty("localBody");
		await fixture.ReadAsync(session.AltUrl, "body-place", token,
			("x", body.GetProperty("positionX").GetRawText()), ("y", body.GetProperty("positionY").GetRawText()));
	}
}
