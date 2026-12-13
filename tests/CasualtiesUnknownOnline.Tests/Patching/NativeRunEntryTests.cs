using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class NativeRunEntryTests
{
	[Fact]
	public void LoadingRead_TracksTheNativeMenuLatch()
	{
		var traverse = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.HarmonyTraverse", throwOnError: true)!;
		// HarmonyX 2.9's MonoMod emitter relies on old CoreCLR internals for by-ref returns.
		// Use its Cecil backend only while the adapter creates the real FieldRef delegates.
		const string backend = "MONOMOD_DMD_TYPE";
		var previous = Environment.GetEnvironmentVariable(backend);
		try
		{
			Environment.SetEnvironmentVariable(backend, "cecil");
			RuntimeHelpers.RunClassConstructor(traverse.TypeHandle);
		}
		finally
		{
			Environment.SetEnvironmentVariable(backend, previous);
		}

		var read = traverse.GetMethod("HasStartedLoading", BindingFlags.NonPublic | BindingFlags.Static)!;
		var menuType = read.GetParameters()[0].ParameterType;
		var menu = RuntimeHelpers.GetUninitializedObject(menuType);
		var latch = menuType.GetField("startedLoading", BindingFlags.NonPublic | BindingFlags.Instance)
			?? throw new InvalidOperationException("The native run-entry latch is missing.");

		Assert.False((bool)read.Invoke(null, [menu])!);
		latch.SetValue(menu, true);
		Assert.True((bool)read.Invoke(null, [menu])!);
	}
}
