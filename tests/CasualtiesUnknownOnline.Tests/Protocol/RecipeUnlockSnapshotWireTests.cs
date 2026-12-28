using System.IO;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Protocol;

public sealed class RecipeUnlockSnapshotWireTests
{
	[Fact]
	public void RecipeSnapshot_SeparatesSharedAndPersonalProgressFromPendingReads()
	{
		var decoded = RoundTrip(new RecipeUnlockSnapshotMsg
		{
			RunEpoch = 42,
			RecipeIndexes = [2, 5],
			PrivateRecipeIndexes = [7, 11],
			MadeBeforeIndexes = [0, 8],
			Pending = [new RecipeUnlockMsg { RunEpoch = 42, RecipeIndex = 0, Personal = true, ReadId = "read" }],
		});

		var report = Assert.Single(decoded.Pending);
		Assert.Equal(42UL, report.RunEpoch);
		Assert.Equal("read", report.ReadId);
		Assert.True(report.Personal);
		Assert.Equal(0, report.RecipeIndex);
		Assert.Equal<int>([0, 8], decoded.MadeBeforeIndexes);
		Assert.Equal(42UL, decoded.RunEpoch);
		Assert.Equal<int>([2, 5], decoded.RecipeIndexes);
		Assert.Equal<int>([7, 11], decoded.PrivateRecipeIndexes);
	}

	private static T RoundTrip<T>(T message)
	{
		using var stream = new MemoryStream();
		ProtoBuf.Serializer.Serialize(stream, message);
		stream.Position = 0;
		return ProtoBuf.Serializer.Deserialize<T>(stream);
	}
}
