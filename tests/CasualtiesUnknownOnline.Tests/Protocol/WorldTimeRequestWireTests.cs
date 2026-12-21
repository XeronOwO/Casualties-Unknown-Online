using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Protocol;

public sealed class WorldTimeRequestWireTests
{
	[Fact]
	public void ScriptedReset_RoundTripsWithItsOrigin()
	{
		var decoded = NetPacket.DecodePayload<WorldTimeRequestMsg>(NetPacket.Encode(NetMsg.WorldTimeRequest,
			new WorldTimeRequestMsg { Speed = WorldTimeSpeed.Fast, Kind = WorldTimeRequestKind.ScriptedReset }));

		Assert.Equal(WorldTimeSpeed.Fast, decoded.Speed);
		Assert.Equal(WorldTimeRequestKind.ScriptedReset, decoded.Kind);
	}

	[Fact]
	public void MissingOriginDefaultsToPermissionGatedManualInput()
	{
		var decoded = NetPacket.DecodePayload<WorldTimeRequestMsg>(NetPacket.Encode(NetMsg.WorldTimeRequest,
			new WorldTimeRequestMsg { Speed = WorldTimeSpeed.Fast }));

		Assert.Equal(WorldTimeRequestKind.Manual, decoded.Kind);
	}
}
