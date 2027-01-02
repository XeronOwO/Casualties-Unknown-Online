using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Preserve the native trap bound's spawn height across physics frames and modifier replay.
/// The same placement hook retains opt-in acceptance tracing.
/// </summary>
[HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.DistributeEntities))]
internal static class WorldGenPlacementProbePatch
{
	private static bool _traceQueries;
	private static readonly ConditionalWeakTable<Component, object> GeneratedComponents = [];
	private static readonly object Generated = new();

	internal static bool WasDistributedByGeneration(Component component) => GeneratedComponents.TryGetValue(component, out _);

	private static void MarkDistributedEntity(GameObject root)
	{
		root.TryGetComponent<BuildingEntity>(out var entity);
		root.TryGetComponent<Item>(out var item);
		MarkDistributedComponents(entity, item, WorldGenRandomIsolation.IsActive);
	}

	// A modifier can place both buildings and loose items. Start can run after generation ends.
	private static void MarkDistributedComponents(BuildingEntity? entity, Item? item, bool generating)
	{
		// A live layer command also uses DistributeEntities. Those copies need normal runtime identities.
		if (!generating)
		{
			return;
		}

		if (entity is { animal: false })
		{
			GeneratedComponents.Add(entity, Generated);
		}

		if (item is not null)
		{
			GeneratedComponents.Add(item, Generated);
		}
	}

	private static void Prefix(WorldGeneration __instance, GameObject basObj, bool isTrap, out string? __state)
	{
		__state = null;
		_traceQueries = false;
		if (!WorldGenRandomIsolation.IsActive || !AppContext.TryGetSwitch("CUO.TraceWorldPlacement", out var enabled) || !enabled)
		{
			return;
		}

		var camera = PlayerCamera.main;
		var body = camera != null ? camera.body : null;
		var bodyY = body != null ? body.transform.position.y : float.NaN;
		var prefab = basObj != null ? basObj.name : "missing";
		var tracedPrefab = AppDomain.CurrentDomain.GetData("CUO.TraceWorldPlacementPrefab") as string ?? "spikestabber";
		_traceQueries = __instance.biomeDepth == 1 && prefab == tracedPrefab;
		__state = $"depth={__instance.biomeDepth} prefab={prefab} trap={isTrap} bodyY={bodyY:R} before={RandomFingerprint()}";
	}

	private static void Postfix(string? __state)
	{
		_traceQueries = false;
		if (__state is not null)
		{
			WorldGenRandomIsolation.Log?.Invoke($"[PlaceProbe] {__state} after={RandomFingerprint()}");
		}
	}

	// All candidate bounds use the entrance height even when the body has moved since placement.
	[HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.DistributeMiniBarrels))]
	internal static class BarrelHeightPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
			UseSpawnHeight(instructions, expected: 1);
	}

	[HarmonyPatch(typeof(WorldGeneration), "WorldPlaceEntities", MethodType.Enumerator)]
	internal static class DirectPlacementPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var placed = AccessTools.Method(typeof(GeneratedElders), nameof(GeneratedElders.Placed));
			var elder = false;
			var sites = 0;
			foreach (var instruction in UseSpawnHeight(instructions, expected: 7))
			{
				yield return instruction;
				if (instruction.opcode == OpCodes.Ldstr)
				{
					elder = Equals(instruction.operand, "thornbackelder");
				}
				else if (elder && instruction.operand is MethodInfo method && method.DeclaringType == typeof(Object)
					&& method.Name == nameof(Object.Instantiate) && method.ReturnType == typeof(Object))
				{
					elder = false;
					sites++;
					yield return new CodeInstruction(OpCodes.Dup);
					yield return new CodeInstruction(OpCodes.Call, placed);
				}
			}
			if (sites != 1)
			{
				throw new InvalidOperationException($"Expected one elder placement, found {sites}.");
			}
		}
	}

	// Every client creates one ascent wreck after the generation flag falls.
	// The ordinary pod is different. Only the winning rider creates that wreck.
	[HarmonyPatch(typeof(WorldGeneration), "FinishWorldGeneration", MethodType.Enumerator)]
	internal static class AscentWreck
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var create = AccessTools.Method(typeof(Utils), nameof(Utils.Create), [typeof(string), typeof(Vector2), typeof(float)]);
			var mark = AccessTools.Method(typeof(AscentWreck), nameof(Mark));
			var wreck = false;
			var sites = 0;
			foreach (var instruction in instructions)
			{
				yield return instruction;
				if (instruction.opcode == OpCodes.Ldstr)
				{
					wreck = Equals(instruction.operand, "highpowereddrillpodbroken");
				}
				else if (wreck && instruction.Calls(create))
				{
					wreck = false;
					sites++;
					yield return new CodeInstruction(OpCodes.Dup);
					yield return new CodeInstruction(OpCodes.Call, mark);
				}
			}

			if (sites != 1)
			{
				throw new InvalidOperationException($"Expected one ascent wreck placement, found {sites}.");
			}
		}

		private static void Mark(GameObject root)
		{
			if (root != null && root.TryGetComponent<BuildingEntity>(out var wreck))
			{
				MarkDistributedComponents(wreck, null, generating: true);
			}
		}
	}

	[HarmonyPatch(typeof(ElderThornbackBehaviour), "Start")]
	internal static class ElderStartPatch
	{
		// Keep the native component and material setup. Only the original spawn owns the excavation.
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var circle = AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.GenerateBlockCircle));
			var clear = AccessTools.Method(typeof(ElderStartPatch), nameof(ClearSpawn));
			var sites = 0;
			foreach (var instruction in instructions)
			{
				if (instruction.Calls(circle))
				{
					sites++;
					yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
					yield return new CodeInstruction(OpCodes.Call, clear);
				}
				else
				{
					yield return instruction;
				}
			}
			if (sites != 1)
			{
				throw new InvalidOperationException($"Expected one elder excavation, found {sites}.");
			}
		}

		private static void ClearSpawn(WorldGeneration world, Vector2 at, int size, ushort block, float chance, float end,
			bool update, bool force, bool ignoreInfinirock, ElderThornbackBehaviour elder)
		{
			if (!elder.TryGetComponent<SpawnReplayMarker>(out _))
			{
				world.GenerateBlockCircle(at, size, block, chance, end, update, force, ignoreInfinirock);
			}
		}
	}

	private static IEnumerable<CodeInstruction> UseSpawnHeight(IEnumerable<CodeInstruction> instructions, int expected)
	{
		var body = AccessTools.PropertyGetter(typeof(WorldGeneration), "body");
		var cameraBody = AccessTools.Field(typeof(PlayerCamera), nameof(PlayerCamera.body));
		var transform = AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform));
		var position = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position));
		var y = AccessTools.Field(typeof(Vector3), nameof(Vector3.y));
		var readHeight = AccessTools.Method(typeof(GeneratedTrapHeight), nameof(GeneratedTrapHeight.Read));
		var code = instructions.ToList();
		var heightSites = 0;
		for (var index = 0; index < code.Count; index++)
		{
			var instruction = code[index];
			yield return instruction;
			if ((instruction.Calls(body) || instruction.LoadsField(cameraBody)) && index + 3 < code.Count
				&& code[index + 1].Calls(transform) && code[index + 2].Calls(position)
				&& Equals(code[index + 3].operand, y))
			{
				if (code.Skip(index + 1).Take(3).Any(part => part.labels.Count != 0 || part.blocks.Count != 0))
				{
					throw new InvalidOperationException("Unexpected branch boundary at the native trap height read.");
				}

				yield return new CodeInstruction(OpCodes.Call, readHeight);
				heightSites++;
				index += 3;
			}
		}
		if (heightSites != expected)
		{
			throw new InvalidOperationException($"Expected {expected} native placement height reads, found {heightSites}.");
		}
	}

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var overlap = AccessTools.Method(typeof(Physics2D), nameof(Physics2D.OverlapPoint), [typeof(Vector2), typeof(int)]);
		var raycast = AccessTools.Method(typeof(Physics2D), nameof(Physics2D.Raycast), [typeof(Vector2), typeof(Vector2), typeof(float), typeof(int)]);
		var traceOverlap = AccessTools.Method(typeof(WorldGenPlacementProbePatch), nameof(TraceOverlap));
		var traceRaycast = AccessTools.Method(typeof(WorldGenPlacementProbePatch), nameof(TraceRaycast));
		var markDistributedEntity = AccessTools.Method(typeof(WorldGenPlacementProbePatch), nameof(MarkDistributedEntity));
		var instantiateSites = 0;
		foreach (var instruction in UseSpawnHeight(instructions, expected: 1))
		{
			if (instruction.Calls(overlap))
			{
				instruction.operand = traceOverlap;
			}
			else if (instruction.Calls(raycast))
			{
				instruction.operand = traceRaycast;
			}

			yield return instruction;
			if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(Object)
				&& method.Name == nameof(Object.Instantiate) && method.IsGenericMethod && method.ReturnType == typeof(GameObject))
			{
				instantiateSites++;
				yield return new CodeInstruction(OpCodes.Dup);
				yield return new CodeInstruction(OpCodes.Call, markDistributedEntity);
			}
		}

		if (instantiateSites != 1)
		{
			throw new InvalidOperationException($"Expected one native placement instantiate, found {instantiateSites}.");
		}
	}

	private static Collider2D TraceOverlap(Vector2 point, int mask)
	{
		var collider = Physics2D.OverlapPoint(point, mask);
		if (_traceQueries)
		{
			WorldGenRandomIsolation.Log?.Invoke($"[PlaceQuery] overlap ({point.x:R},{point.y:R}) {ColliderName(collider)}");
		}

		return collider;
	}

	private static RaycastHit2D TraceRaycast(Vector2 point, Vector2 direction, float distance, int mask)
	{
		var hit = Physics2D.Raycast(point, direction, distance, mask);
		if (_traceQueries)
		{
			WorldGenRandomIsolation.Log?.Invoke($"[PlaceQuery] ray ({point.x:R},{point.y:R}) hit=({hit.point.x:R},{hit.point.y:R}) {ColliderName(hit.collider)}");
		}

		return hit;
	}

	private static string ColliderName(Collider2D collider) => collider != null ? collider.gameObject.name : "miss";

	private static string RandomFingerprint() => BitConverter.ToString(RandomStateSerializer.Serialize(Random.state));
}
