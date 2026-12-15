using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Unit")]
public class ChainedBlastPolicyTests
{
	[Theory]
	[InlineData(true, 0.2f, false, true)]
	[InlineData(true, ChainedBlastPolicy.FiringLine, false, false)]
	[InlineData(true, 0.1f, true, false)]
	[InlineData(false, 0.1f, false, false)]
	[InlineData(true, 1f, false, false)]
	public void OnlyANativeChainPublishesAnEvent(bool nativeRan, float health, bool alreadyExploded, bool report) =>
		Assert.Equal(report, ChainedBlastPolicy.ShouldReport(nativeRan, health, alreadyExploded));
}
