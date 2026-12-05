using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
public class TraderRenderFluidTests
{
	[Theory]
	[InlineData(0, 0, true)]
	[InlineData(2, 1, true)]
	[InlineData(-1, 0, false)]
	[InlineData(0, -1, false)]
	[InlineData(3, 0, false)]
	[InlineData(0, 2, false)]
	public void Render_clears_only_a_cell_in_the_live_fluid_grid(int x, int y, bool inside)
	{
		var fluid = new byte[,] { { 7, 7 }, { 7, 7 }, { 7, 7 } };
		var patch = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Patches.TraderPatches+TraderRenderFluidPatch", throwOnError: true)!;
		var write = patch.GetMethod("WriteFluidCell", BindingFlags.Static | BindingFlags.NonPublic)!;
		write.Invoke(null, [fluid, x, y, (byte)0]);

		for (var column = 0; column < fluid.GetLength(0); column++)
		{
			for (var row = 0; row < fluid.GetLength(1); row++)
			{
				Assert.Equal(inside && column == x && row == y ? (byte)0 : (byte)7, fluid[column, row]);
			}
		}
	}
}
