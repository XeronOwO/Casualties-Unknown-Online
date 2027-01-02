using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class EnemyCombatPatchTests
{
	[Fact]
	public void TargetQueryFeedsBothNativeBranchesAfterTimerDecrement()
	{
		var code = Apply("Update", "EnemyTargetingPatches+SpiderHandlerTargetPatch");
		var query = Call(code, "FindTarget");
		Assert.DoesNotContain(code, op => op.operand is MethodInfo { Name: "OverlapCircle" });
		Assert.InRange(code.FindIndex(IsStore("moveTime")), 0, query - 1);
		Assert.True(code.FindLastIndex(IsStore("moveTime")) > query);
		Assert.True(code[query + 3].operand is MethodInfo { Name: "get_HasValue" });
		var reads = code.FindAll(op => op.operand is MethodInfo { Name: "get_Value", DeclaringType.IsGenericType: true } method
			&& method.DeclaringType.GetGenericTypeDefinition() == typeof(Nullable<>));
		Assert.Equal(2, reads.Count);
		var retreat = code.FindIndex(op => op.operand is FieldInfo { Name: "retreatHealth" });
		Assert.InRange(retreat, query + 4, code.IndexOf(reads[0]) - 1);
		Assert.InRange(code.FindIndex(IsStore("target")), code.IndexOf(reads[0]), code.IndexOf(reads[1]));
		Assert.True(code.IndexOf(reads[1]) < code.FindLastIndex(IsStore("target")));
		Assert.True(code.IndexOf(reads[1]) < Call(code, "LinecastAll"));
		Assert.InRange(Call(code, "ChaseVisible"), Call(code, "LinecastAll") + 1, Call(code, "SetTimeScale") - 1);
		Assert.DoesNotContain(code, op => op.operand is MethodInfo { Name: "PlayThreatMusic" });
	}

	[Fact]
	public void OnlyTheItemBranchCanReportAndItKeepsTheNativeGatesAndEffects()
	{
		var code = Apply("OnCollisionEnter2D", "EnemyItemHitPatch");
		var distance = Call(code, "PlayerDistance");
		var apply = Call(code, "ApplyItemHealth");
		var earlyExit = code.FindIndex(op => op.opcode == OpCodes.Ret);
		Assert.Contains(code.Take(earlyExit), op => op.operand is FieldInfo { Name: "biteCooldown" });
		Assert.Contains(code.Take(earlyExit), op => op.operand is FieldInfo { Name: "stunTime" });
		Assert.InRange(Call(code, "set_health"), earlyExit + 1, distance - 1);
		Assert.Contains(code.Take(distance), op => op.LoadsConstant(2f));
		Assert.True(code[distance + 1].LoadsConstant(50f));
		Assert.InRange(apply, distance + 2, Call(code, "AnimalHit") - 1);
		Assert.Contains(code.Skip(distance).Take(apply - distance), op => op.LoadsConstant(0.66f));
		Assert.Contains(code.Skip(apply), op => op.LoadsConstant(1.5f));
		Assert.Equal(2, code.FindAll(IsStore("threatWorkaround")).Count);
	}

	private static Predicate<CodeInstruction> IsStore(string field) => op =>
		op.opcode == OpCodes.Stfld && op.operand is FieldInfo info && info.Name == field;

	private static int Call(List<CodeInstruction> code, string name) =>
		code.IndexOf(Assert.Single(code, op => op.operand is MethodInfo method && method.Name == name));

	[Theory]
	[InlineData("AscentMusic", "Ascent")]
	[InlineData("EscapeMusic", "Escape")]
	public void LayerTrackVoicesHavePriorityBeforePlayback(string entry, string patch)
	{
		var code = Apply(entry, "EncounterMusicPatches+" + patch, "MusicManager", iterator: true);
		Assert.Single(code, op => op.operand is MethodInfo { Name: "PlayLayer" });
		Assert.DoesNotContain(code, op => op.operand is MethodInfo { Name: "Play", DeclaringType.Name: "AudioSource" });
	}

	[Fact]
	public void ElderStageChangesKeepBothThreatPathsAndTheTrackSwitchLocal()
	{
		var code = Apply("Update", "EnemyProximityPatches+ElderThornbackUpdatePatch", "ElderThornbackBehaviour");
		var cues = code.Where(op => op.operand is MethodInfo { DeclaringType.Name: "ElderThornbackUpdatePatch" }).ToArray();
		Assert.Equal(["Threat", "Stop", "Start", "Threat"], cues.Select(op => ((MethodInfo)op.operand).Name));
		Assert.All(cues, op => Assert.Equal(OpCodes.Ldarg_0, code[code.IndexOf(op) - 1].opcode));
		Assert.Contains(code, op => op.operand is FieldInfo { Name: "stage" } && op.opcode == OpCodes.Stfld);
	}

	private static List<CodeInstruction> Apply(string method, string patchName, string owner = "SpiderHandler", bool iterator = false)
	{
		var type = GameAssemblyHost.Game.GetType(owner, throwOnError: true)!;
		var native = AccessTools.Method(type, method);
		if (iterator)
		{
			native = AccessTools.EnumeratorMoveNext(native);
		}
		var generator = new DynamicMethod(method, native.ReturnType, [native.DeclaringType!, .. native.GetParameters().Select(p => p.ParameterType)]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(native, generator);
		var patch = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Patches." + patchName, throwOnError: true)!;
		var transpile = patch.GetMethod("Transpiler", BindingFlags.Static | BindingFlags.NonPublic)!;
		return ((IEnumerable<CodeInstruction>)transpile.Invoke(null, transpile.GetParameters().Length == 2
			? [original, generator] : [original])!).ToList();
	}
}
