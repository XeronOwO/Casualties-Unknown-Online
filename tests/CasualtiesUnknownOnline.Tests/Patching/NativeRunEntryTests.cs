using System;
using System.Reflection;
using System.Runtime.Serialization;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
public class NativeRunEntryTests
{
	[Fact]
	public void LoadingRead_TracksTheNativeMenuLatch()
	{
		var read = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.HarmonyTraverse", throwOnError: true)!
			.GetMethod("HasStartedLoading", BindingFlags.NonPublic | BindingFlags.Static)!;
		var menuType = read.GetParameters()[0].ParameterType;
		var menu = FormatterServices.GetUninitializedObject(menuType);
		var latch = menuType.GetField("startedLoading", BindingFlags.NonPublic | BindingFlags.Instance)
			?? throw new InvalidOperationException("The native run-entry latch is missing.");

		Assert.False((bool)read.Invoke(null, [menu])!);
		latch.SetValue(menu, true);
		Assert.True((bool)read.Invoke(null, [menu])!);
	}
}
