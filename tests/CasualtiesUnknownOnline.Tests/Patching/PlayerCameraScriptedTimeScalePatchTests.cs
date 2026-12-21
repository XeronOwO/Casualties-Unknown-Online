extern alias GameRef;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Reflection.Emit;
using HarmonyLib;
using Xunit;
using PlayerCamera = GameRef::PlayerCamera;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public sealed class PlayerCameraScriptedTimeScalePatchTests
{
	private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;

	[Theory]
	[InlineData("LastStandSequence", "Patches.PlayerCameraLastStandTimeScalePatch")]
	[InlineData("FlashBrain", "Patches.PlayerCameraBrainFlashTimeScalePatch")]
	[InlineData("FlashBrief", "Patches.PlayerCameraBriefFlashTimeScalePatch")]
	public void PatchTargetsIteratorMoveNextAndReplacesItsNativeReset(string methodName, string patchName)
	{
		var declaration = AccessTools.Method(typeof(PlayerCamera), methodName)!;
		Assert.NotNull(declaration.GetCustomAttribute<IteratorStateMachineAttribute>());
		var moveNext = AccessTools.EnumeratorMoveNext(declaration);
		var patch = Adapter(patchName);
		var patchInfo = patch.GetCustomAttribute<HarmonyPatch>()!.info;
		var inventory = Adapter("Patches.PatchInventory").GetMethod("InstalledMethod", Static)!;
		Assert.Equal(moveNext, inventory.Invoke(null, [patchInfo, declaration]));

		var setter = AccessTools.Method(typeof(PlayerCamera), nameof(PlayerCamera.SetTimeScale));
		var original = new List<CodeInstruction> { new(OpCodes.Callvirt, setter) };

		var transpiler = patch.GetMethod("Transpiler", Static)!;
		var rewritten = ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, [original])!).ToArray();
		var reset = Adapter("Patches.PlayerCameraScriptedTimeScalePatches").GetMethod("Reset", Static)!;
		Assert.Single(rewritten.Where(instruction => instruction.Calls(reset)));
		Assert.DoesNotContain(rewritten, instruction => instruction.Calls(setter));
	}

	private static Type Adapter(string name) => GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter." + name, true)!;
}
