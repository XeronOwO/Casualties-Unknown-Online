using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Tests.Fakes;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;
using static CasualtiesUnknownOnline.Tests.Session.NativeGameplayFixture;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class CommandExplosionTests
{
	[Fact]
	public void OnlyCommittedExplosionsReplayAndTheGuestNeverWritesTheWorld()
	{
		var (host, guest, _) = Pair();
		const string options = "1-2 3-4 0.2 0 0 0 0.3 5-6 200 12 10 0.1 explosion";
		Assert.True(Console(host).TryExecute("/explode 4,5 " + options));
		Assert.Equal(["4.0,5.0 " + options], Port(guest).BlastEffects);
		Assert.True(Console(host).TryExecute("/explode 4,5"));
		Assert.Equal(2, Port(guest).BlastEffects.Count);
		Port(host).AllowApply = false;
		Assert.True(Console(host).TryExecute("/explode 4,5"));
		Assert.True(Console(host).TryExecute("/explode 4,5 4-1"));
		Assert.Equal(2, Port(guest).BlastEffects.Count);
		Assert.Empty(Port(guest).Actions);
		Assert.Empty(Port(host).BlastEffects);
	}

	[Fact]
	public void BlastReplayRequiresAnAbsolutePointAndTheCurrentHostAndLayer()
	{
		var (host, guest, network) = Pair();
		var msg = new GameplayInstructionMsg
		{
			Name = "explode",
			Generation = WorldGenerationReports.StampOf(host, layerOverride: 1),
			Issuer = HostId,
			Arguments = ["2,3"]
		};
		void Deliver() => network.Deliver(HostId, GuestId, NetPacket.Encode(NetMsg.GameplayInstruction, msg));
		Deliver();
		msg.Generation = WorldGenerationReports.StampOf(host);
		network.Deliver(GuestId, HostId, NetPacket.Encode(NetMsg.GameplayInstruction, msg));
		msg.Arguments = ["player"];
		Deliver();
		msg.Arguments = ["2,3", "0-NaN"];
		Deliver();
		msg.Arguments = ["2,3"];
		msg.ReceiptId = 7;
		Deliver();
		Assert.Empty(Port(guest).BlastEffects);
		Assert.Empty(Port(host).BlastEffects);
		msg.ReceiptId = 0;
		Deliver();
		Assert.Equal(["2,3"], Port(guest).BlastEffects);
		Assert.Empty(Port(guest).Actions);
	}
}
