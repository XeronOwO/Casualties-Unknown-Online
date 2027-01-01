using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class TurretCountdownTests
{
	[Fact]
	public void OnlyTheSelfDestructWarningFollowsTheTurretThatStartedIt()
	{
		var type = GameAssemblyHost.Game.GetType("TurretScript", throwOnError: true)!;
		var update = AccessTools.Method(type, "Update");
		var generator = new DynamicMethod(update.Name, update.ReturnType, [type]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(update, generator);
		var before = original.Select(op => (op.opcode, op.operand)).ToList();
		var clip = original.FindIndex(op => op.opcode == OpCodes.Ldstr && op.operand is "turretcount");
		Assert.True(clip >= 0);
		var play = original.FindIndex(clip, op => op.operand is MethodInfo { Name: "Play", DeclaringType.Name: "Sound" });
		Assert.True(play > clip);
		var call = Assert.IsAssignableFrom<MethodInfo>(original[play].operand);
		var follow = play - call.GetParameters().Length + Array.FindIndex(call.GetParameters(), p => p.Name == "follow");
		Assert.True(follow > clip);
		Assert.Equal(OpCodes.Ldnull, original[follow].opcode);

		var patched = TrapTurretPatch.SelfDestructPatch.Transpiler(original).ToList();
		Assert.Equal(OpCodes.Ldarg_0, patched[follow].opcode);
		var getter = Assert.IsAssignableFrom<MethodInfo>(patched[follow + 1].operand);
		Assert.Equal(OpCodes.Call, patched[follow + 1].opcode);
		Assert.Equal("UnityEngine.Component", getter.DeclaringType?.FullName);
		Assert.Equal("get_transform", getter.Name);
		Assert.Equal(before.Take(follow), patched.Take(follow).Select(op => (op.opcode, op.operand)));
		Assert.Equal(before.Skip(follow + 1), patched.Skip(follow + 2).Select(op => (op.opcode, op.operand)));
	}
}
