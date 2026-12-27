using System.Linq;
using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
public sealed class NativeStructureCompositionTests
{
	[Fact]
	public void NativeStructurePlacer_UsesTheLowLevelBlockWriter()
	{
		var placer = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.World.NativeStructurePlacer",
			throwOnError: true)!;
		var constructor = Assert.Single(placer.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
		var parameterTypes = constructor.GetParameters().Select(parameter => parameter.ParameterType.Name).ToArray();

		Assert.Contains("IWorldBlockWritePort", parameterTypes);
		Assert.DoesNotContain("ICommandBlockAccess", parameterTypes);
	}
}
