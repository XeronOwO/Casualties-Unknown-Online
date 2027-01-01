using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class PlayerCameraDragPhysicsTests
{
	[Fact]
	public void SkippingAStaticDragCannotSkipAnyOtherNativeFixedStepMutation()
	{
		var camera = GameAssemblyHost.Game.GetType("PlayerCamera", throwOnError: true)!;
		var step = AccessTools.Method(camera, "FixedUpdate");
		var generator = new DynamicMethod(step.Name, step.ReturnType, [camera]).GetILGenerator();
		var instructions = PatchProcessor.GetOriginalInstructions(step, generator);
		Assert.DoesNotContain(instructions, i => i.opcode == OpCodes.Stfld || i.opcode == OpCodes.Stsfld);
		var calls = instructions.Select(i => i.operand).OfType<MethodInfo>().ToArray();
		Assert.Equal(["set_velocity", "set_angularVelocity"], calls.Where(method => method.ReturnType == typeof(void)).Select(method => method.Name));
		Assert.Contains(instructions, i => i.operand is FieldInfo { Name: "dragItem" });
	}
}
