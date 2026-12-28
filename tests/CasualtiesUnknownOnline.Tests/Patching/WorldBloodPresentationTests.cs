using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// The player world-blood presentation bridge contract: the coordinator that
/// reports a locally-spawned decal and the replay helper that reproduces it on
/// a peer's world must keep their surfaces stable. The adapter is loaded
/// reflectively because it references Unity/game types.
/// </summary>
[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class WorldBloodPresentationTests
{
	private const string SyncTypeName =
		"CasualtiesUnknownOnline.GameAdapter.World.WorldBloodSync";
	private const string ReplayTypeName =
		"CasualtiesUnknownOnline.GameAdapter.World.WorldBloodReplay";

	[Fact]
	public void WorldBloodSync_HasReportSurface()
	{
		var type = GameAssemblyHost.Adapter.GetType(SyncTypeName, throwOnError: false)
			?? throw new InvalidOperationException("WorldBloodSync type not found in the adapter assembly.");

		var report = type.GetMethod("Report", BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("WorldBloodSync.Report not found.");
		var parameters = report.GetParameters();
		Assert.Equal(2, parameters.Length);
		Assert.Equal("UnityEngine.SpriteRenderer", parameters[0].ParameterType.FullName);
		Assert.Equal("System.Boolean", parameters[1].ParameterType.FullName);
		Assert.Equal(typeof(void), report.ReturnType);

		Assert.NotNull(type.GetMethod("BindToSession", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
		Assert.NotNull(type.GetMethod("Unbind", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
	}

	[Fact]
	public void ReportsEachActualStainAndLeavesTheNativeParticleLoopIntact()
	{
		var particle = GameAssemblyHost.Game.GetType("BleedParticle", true)!;
		var update = particle.GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)!;
		var generator = new DynamicMethod(update.Name, update.ReturnType, [particle]).GetILGenerator();
		var source = PatchProcessor.GetOriginalInstructions(update, generator);
		var code = BleedParticleWorldBloodPatch.Transpiler(source).ToList();
		var hook = AccessTools.Method(typeof(BleedParticleWorldBloodPatch), "Apply");
		var calls = Enumerable.Range(0, code.Count).Where(i => code[i].Calls(hook)).ToArray();
		Assert.Equal(2, calls.Length);
		Assert.Equal(OpCodes.Ldc_I4_1, code[calls[0] - 1].opcode);
		Assert.Equal(OpCodes.Ldc_I4_0, code[calls[1] - 1].opcode);
		Assert.All(calls, i => Assert.Equal(OpCodes.Ldarg_0, code[i - 2].opcode));
		Assert.Single(code, op => op.operand is MethodInfo { Name: "GetParticles" });
		Assert.Single(code, op => op.operand is MethodInfo { Name: "Play", DeclaringType.Name: "Sound" });
		Assert.Equal(2, code.Count(op => op.operand is MethodInfo { Name: "Instantiate" }));
		Assert.Equal(2, code.Count(op => op.operand is MethodInfo { Name: "Destroy" }));
		Assert.NotNull(AccessTools.Method(typeof(BleedParticleWorldBloodPatch), "Prefix"));
	}

	[Fact]
	public void WorldBloodReplay_HasPlaySurface()
	{
		var type = GameAssemblyHost.Adapter.GetType(ReplayTypeName, throwOnError: false)
			?? throw new InvalidOperationException("WorldBloodReplay type not found in the adapter assembly.");

		var play = type.GetMethod("Play", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("WorldBloodReplay.Play not found.");
		var parameters = play.GetParameters();
		Assert.Equal(2, parameters.Length);
		Assert.Equal("GameAdapterLiquidContentProvider", parameters[1].ParameterType.Name);
		Assert.Equal("CasualtiesUnknownOnline.Runtime.Protocol.Messages.WorldBloodSpawnMsg", parameters[0].ParameterType.FullName);
		Assert.Equal(typeof(void), play.ReturnType);
	}
}
