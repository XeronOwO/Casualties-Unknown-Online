using System.IO;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Protocol;

public sealed class RecipeUnlockSnapshotWireTests
{
	[Fact]
	public void RecipeSnapshot_CarriesTheRunAndSeparateVisibilitySet()
	{
		var decoded = RoundTrip(new RecipeUnlockSnapshotMsg
		{
			RunEpoch = 42,
			RecipeIndexes = [2, 5],
			SharedRecipeIndexes = [7, 11],
		});

		Assert.Equal(42UL, decoded.RunEpoch);
		Assert.Equal<int>([2, 5], decoded.RecipeIndexes);
		Assert.Equal<int>([7, 11], decoded.SharedRecipeIndexes);
	}

	private static T RoundTrip<T>(T message)
	{
		using var stream = new MemoryStream();
		ProtoBuf.Serializer.Serialize(stream, message);
		stream.Position = 0;
		return ProtoBuf.Serializer.Deserialize<T>(stream);
	}
}
