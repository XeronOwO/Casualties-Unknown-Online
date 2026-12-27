using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class NativeStructureReplayAddressTests
{
	[Theory]
	[InlineData("BioContainer", 7)]
	[InlineData("Structures/BrickLoot", 19)]
	public void AddressRoundTrips(string resourcePath, int childIndex)
	{
		var encoded = NativeStructureReplayAddressCodec.Format(resourcePath, childIndex);

		Assert.True(NativeStructureReplayAddressCodec.TryParse(encoded, out var decoded));
		Assert.Equal(new NativeStructureReplayAddress(resourcePath, childIndex), decoded);
	}

	[Theory]
	[InlineData("")]
	[InlineData("BioContainer#7")]
	[InlineData("cuo-structure-child/#7")]
	[InlineData("cuo-structure-child/BioContainer#")]
	[InlineData("cuo-structure-child/BioContainer#-1")]
	[InlineData("cuo-structure-child/BioContainer#x")]
	public void MalformedAddressesAreRejected(string encoded)
	{
		Assert.False(NativeStructureReplayAddressCodec.TryParse(encoded, out _));
	}
}
