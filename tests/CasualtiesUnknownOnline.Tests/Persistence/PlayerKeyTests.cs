using CasualtiesUnknownOnline.Runtime.Persistence;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public class PlayerKeyTests
{
	[Theory]
	[InlineData("name-player")]
	[InlineData("key-00123")]
	[InlineData("steam-0")]
	[InlineData("steam-001")]
	[InlineData("steam-18446744073709551616")]
	[InlineData("steam-1/other")]
	public void RejectsInvalidOrNameBasedKeys(string key) => Assert.False(PlayerKey.IsValid(key));

	[Fact]
	public void AccountAndFullFingerprintAreSeparateNamespaces()
	{
		Assert.True(PlayerKey.IsValid(PlayerKey.ForSteam(ulong.MaxValue)));
		Assert.True(PlayerKey.IsValid(PlayerKey.ForDirect(new string('e', 64))));
		Assert.False(PlayerKey.IsValid(PlayerKey.ForDirect(new string('g', 64))));
	}
}
