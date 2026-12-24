using System;
using System.Reflection;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// The guest-side fluid-presentation replay surface contract: the adapter must
/// keep the class that turns a <see cref="FluidPresentationMsg"/> into a
/// WaterPusher / waterflow sound, and the host authority must keep the
/// push-cadence helper. The tests load the adapter reflectively (the test
/// project never compile-references GameAdapter).
/// </summary>
[Trait("Category", "Integration")]
public class FluidPresentationContractTests
{
	[Fact]
	public void FluidPresentationApplication_Exists_AndHasApply()
	{
		var type = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.World.FluidPresentationApplication",
			throwOnError: false)
			?? throw new InvalidOperationException("FluidPresentationApplication type not found in the adapter assembly.");

		var apply = type.GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
		Assert.NotNull(apply);
		var parameters = apply!.GetParameters();
		Assert.Single(parameters);
		Assert.Equal(typeof(FluidPresentationMsg), parameters[0].ParameterType);
	}

	[Fact]
	public void FluidPresentationApplication_HasWaterPusherSpawner()
	{
		var type = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.World.FluidPresentationApplication",
			throwOnError: false)
			?? throw new InvalidOperationException("FluidPresentationApplication type not found in the adapter assembly.");

		var spawn = type.GetMethod("SpawnWaterPusher", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
		Assert.NotNull(spawn);

		var pusher = GameAssemblyHost.Game.GetType("WaterPusher", throwOnError: false)
			?? throw new InvalidOperationException("WaterPusher not found in the game assembly.");
		Assert.NotNull(pusher.GetField("direction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
	}

	[Theory]
	[InlineData(true, 0, true)]
	[InlineData(true, 1, false)]
	[InlineData(true, 10, false)]
	[InlineData(false, 0, false)]
	public void GuestPushUsesTheCompletedNativeMoveEvenWhenHostingStartsMidCycle(bool enabled, int afterMove, bool sent)
	{
		var authority = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.World.FluidSimulationAuthority", throwOnError: true)!;
		var game = GameAssemblyHost.Game.GetType("FluidManager", throwOnError: true)!;
		const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
		Assert.Equal(typeof(int), game.GetField("waterMoveCount", fields)?.FieldType);
		Assert.Null(authority.GetField("_waterMoveCount", fields));
		var pushed = authority.GetMethod("NativeMovePushed", BindingFlags.NonPublic | BindingFlags.Static);
		Assert.NotNull(pushed);
		Assert.Equal(sent, (bool)pushed.Invoke(null, [enabled, afterMove])!);
	}

	[Fact]
	public void FluidSimulationAuthority_KeepsPushCadenceHelper()
	{
		var type = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.World.FluidSimulationAuthority",
			throwOnError: false)
			?? throw new InvalidOperationException("FluidSimulationAuthority type not found in the adapter assembly.");

		var helper = type.GetMethod("SendWaterPushIfDue", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
		Assert.NotNull(helper);
		var parameters = helper!.GetParameters();
		Assert.True(parameters.Length == 4,
			$"SendWaterPushIfDue must take (FluidManager, Vector2Int, Vector2, Dictionary<...>), got {parameters.Length} parameter(s)");
		Assert.Equal("FluidManager", parameters[0].ParameterType.Name);
		Assert.Equal("Vector2Int", parameters[1].ParameterType.Name);
		Assert.Equal("Vector2", parameters[2].ParameterType.Name);
		Assert.Equal("Dictionary`2", parameters[3].ParameterType.Name);
	}
}
