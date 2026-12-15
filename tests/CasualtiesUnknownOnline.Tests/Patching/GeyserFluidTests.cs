using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class GeyserFluidTests
{
	[Fact]
	public void Update_OnlyRedirectsTheGridWrite()
	{
		var geyser = GameAssemblyHost.Game.GetType("GeyserScript", throwOnError: true)!;
		var update = geyser.GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)!;
		var generator = new DynamicMethod(update.Name, update.ReturnType, [geyser]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(update, generator);
		var code = GeyserFluidPatch.Transpiler(original).ToList();
		Assert.Single(code, op => op.Calls(AccessTools.Method(typeof(GeyserFluidPatch), nameof(GeyserFluidPatch.WriteLiquid))));
		Assert.DoesNotContain(code, op => op.Calls(AccessTools.Method(typeof(byte[,]), "Set")));
		Assert.Contains(code, op => op.Calls(geyser.GetMethod("Activate")));
		Assert.Contains(code, op => op.Calls(geyser.GetMethod("TryRumble")));
	}

	[Fact]
	public void EdgeOffsets_DoNotWrapOrConcentrateLiquidOnTheBorder()
	{
		var grid = new byte[3, 7];
		for (var offset = 0; offset < 10; offset++)
		{
			GeyserFluidPatch.WriteLiquid(grid, 2, 5 + offset, (byte)(1 + offset));
		}
		GeyserFluidPatch.WriteLiquid(grid, -1, 0, 6);
		GeyserFluidPatch.WriteLiquid(grid, 3, 6, 6);
		GeyserFluidPatch.WriteLiquid(grid, 1, -1, 6);
		Assert.Equal(1, grid[2, 5]);
		Assert.Equal(2, grid[2, 6]);
		Assert.Equal(2, grid.Cast<byte>().Count(value => value != 0));
	}
}
