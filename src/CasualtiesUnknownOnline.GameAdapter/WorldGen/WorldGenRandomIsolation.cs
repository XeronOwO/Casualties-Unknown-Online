using System;
using System.Collections;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>
/// Makes the world-generation random stream deterministic across peers.
/// The game consumes UnityEngine.Random — one global stream — from many places
/// at once: generation coroutines, Body.Update sound/particle effects
/// (Body.cs:1169-1184 footstep pitch, 3437-3499 radiation), earthquake timers
/// (WorldGeneration.cs:857-901). Generation itself is a cross-frame coroutine
/// (WorldGeneration.cs:1534) that yields every ~100 columns, so without
/// isolation the stream diverges between peers at every suspension point:
/// host and guest start from the same captured Random.state
/// (WorldStartParams.RandomState) but the stream they continue from is
/// polluted by frame-rate-dependent consumers in between.
///
/// Wrap drives native generation and preserves its random state across
/// suspension. Each named pass starts on a stable stream so a change
/// inside a structure cannot reroll the cave or the next layer.
/// </summary>
internal static class WorldGenRandomIsolation
{
	private static readonly Stack<Random.State> _genStates = new();

	/// <summary>Diagnostics hook (bound by the adapter at construction) — generation-stream segment fingerprints for peer log comparison.</summary>
	internal static Action<string>? Log;

	private static int _segments;
	private static string? _activeFrame;

	/// <summary>The generation's per-client facts at the save — the chip stage draws one or two values depending on them (the block-table divergence lands there).</summary>
	private static string WorldFacts()
	{
		var world = WorldGeneration.world;
		if (world is null)
		{
			return "world=?";
		}

		var merc = AccessTools.Field(typeof(WorldGeneration), "isMercRun")?.GetValue(world);
		var depth = AccessTools.Field(typeof(WorldGeneration), "biomeDepth")?.GetValue(world);
		var h = AccessTools.Field(typeof(WorldGeneration), "height")?.GetValue(world);
		var w = AccessTools.Field(typeof(WorldGeneration), "width")?.GetValue(world);
		return $"merc={merc} depth={depth} h={h} w={w}";
	}
	private static string? _lastSavedHex;

	/// <summary>True while a wrapped generation is driving — the window in which the placement probe
	/// records what the generator placed (see <c>WorldGenPlacementProbePatch</c>).</summary>
	internal static bool IsActive { get; private set; }
	private static WorldStartParams? _layer;
	private static Random.State _generation;
	internal static bool InStep { get; private set; }

	internal static void SetLayer(WorldStartParams layer) => _layer = layer;
	internal static byte? Season => InStep ? _layer?.Seed.Season : null;

	internal static int? Stream(uint pass) =>
		_layer is { } layer ? layer.Seed.Stream(layer.EndlessLoops, layer.BiomeDepth, pass) : null;

	private static void Save()
	{
		_genStates.Push(Random.state);
		_segments++;
		_lastSavedHex = StateHex();
		// Fingerprint every early segment (the divergence point is what matters),
		// then sample the tail — a full 1024-column generation is ~40 segments.
		if (Log is not null && (_segments <= 24 || _segments % 8 == 0))
		{
			Log($"[GenStream] segment {_segments}: {_lastSavedHex} stage={_activeFrame ?? "?"} {WorldFacts()}");
		}
	}


	private static void Restore()
	{
		// Diagnostics (layer-modifier hunt): the state BEFORE the restore is the
		// polluted public stream (real-time consumers ran during the yield), the
		// popped value is the saved segment state. If the restore does not land
		// on the saved state, the save/restore pairing is off.
		var before = StateHex();
		Random.state = _genStates.Pop();
		if (Log is not null)
		{
			Log($"[GenStream] restore before={before} after={StateHex()} expect={_lastSavedHex}");
		}
		_lastSavedHex = null;
	}

	private static string StateHex() => BitConverter.ToString(RandomStateSerializer.Serialize(Random.state)).Replace("-", "");

	/// <summary>
	/// Drive a generation sub-coroutine with the generation stream isolated from the public
	/// stream. Nested generation coroutines are driven recursively (their consumption is the
	/// outer segment's continuation). A wait instruction (UnityEngine.CustomYieldInstruction —
	/// WaitUntil/WaitWhile) is an enumerator too, but it is a WAIT: it is handed to the engine
	/// whole. Seal the state across the entire wait, including any delay for the host decision.
	/// </summary>
	private static IEnumerator Drive(IEnumerator sub, IPatchBridge adapter, bool resetFirst)
	{
		// Only the body of a generation step may use its private stream. In particular,
		// frame effects and the first gameplay tick after a yield keep their own draws.
		var steps = GenerateSteps(sub, adapter, resetFirst);
		while (true)
		{
			var live = Random.state;
			try
			{
				InStep = true;
				Random.state = _generation;
				if (!steps.MoveNext())
				{
					yield break;
				}
			}
			finally
			{
				InStep = false;
				_generation = Random.state;
				Random.state = live;
			}
			yield return steps.Current;
		}
	}

	private static IEnumerator GenerateSteps(IEnumerator sub, IPatchBridge adapter, bool resetFirst)
	{
		var finishing = sub.GetType().Name.Contains("FinishWorldGeneration");
		if (resetFirst)
		{
			// First MoveNext of the TOP-level drive: reset the stream
			// immediately before the first generation segment consumes any
			// Random. The reset and the first consumption share one coroutine
			// step — no frame boundary — so whatever the scene consumed in
			// between is overwritten.
			adapter.ResetGenStreamToBaseline();
		}
		else if (Pass(sub.GetType()) is { } pass && Stream(pass) is { } seed)
		{
			Random.InitState(seed);
		}

		while (sub.MoveNext())
		{
			var current = sub.Current;
			var nested = current as IEnumerator;
			var kind = GenerationYield.Classify(nested is not null, current is CustomYieldInstruction);
			if (kind == GenerationYield.Kind.Nested)
			{
				var nestedBefore = StateHex();
				// Resume the parent at its own next draw, including when a
				// structure pass interrupts terrain generation.
				var nestedName = nested!.GetType().Name;
				var ownSegment = Pass(nested.GetType()).HasValue;
				if (ownSegment)
				{
					_activeFrame = nestedName;
					Save();
				}

				yield return Drive(nested, adapter, resetFirst: false);
				if (ownSegment)
				{
					Restore();
				}

				if (nestedName.Contains("WorldPlaceEntities"))
				{
					GeneratedStructureBodies.Release();
				}

				if (Log is not null)
				{
					Log($"[GenStream] nested {nestedName} before={nestedBefore} after={StateHex()} {WorldFacts()}");
				}

				continue;
			}

			if (kind == GenerationYield.Kind.Wait)
			{
				// The final fade follows mini-barrel placement. Resume from exactly that RNG position.
				var state = Random.state;
				yield return current;
				if (finishing)
				{
					LayerModifierDecision.Status status;
					while ((status = adapter.WorldGen.PollModifierDraw()) == LayerModifierDecision.Status.Waiting)
					{
						yield return null;
					}
					if (status is LayerModifierDecision.Status.Cancelled or LayerModifierDecision.Status.Aborted)
					{
						if (PlayerCamera.main != null)
						{
							PlayerCamera.main.ToMainMenu();
						}
						yield break;
					}
				}
				Random.state = state;
				continue;
			}

			_activeFrame = sub.GetType().Name;
			Save();
			yield return current;
			Restore();
		}

		// Clear and chunk setup also toggle generatingWorld. Only a completed finish owns a ground census.
		if (finishing)
		{
			adapter.WorldGen.OnWorldGenerated();
		}
	}

	/// <summary>
	/// Stable pass IDs for the supported native build. Compiler-generated ordinal
	/// suffixes can change without changing the generator. The border pass wraps
	/// native generation with mod structures and consumes one continuous stream.
	/// </summary>
	private static uint? Pass(Type type)
	{
		if (type.DeclaringType == typeof(StructureWorldGenDistribution))
		{
			return 5;
		}
		var name = type.Name;
		var end = name.IndexOf('>');
		return end <= 1 ? null : name.Substring(1, end - 1) switch
		{
			"WorldPreprocess" => 1U,
			"WorldCreateBackground" => 2U,
			"WorldGenerateTerrain" => 3U,
			"WorldGenerateStructures" => 4U,
			"WorldGenerateWorldBorders" => 5U,
			"WorldPlaceChip" => 6U,
			"WorldPlacePlayer" => 7U,
			"WorldPlaceEntities" => 8U,
			"FinishWorldGeneration" => 9U,
			_ => null,
		};
	}

	/// <summary>
	/// Wrap the game's own GenerateWorld coroutine so the generation random
	/// stream is sealed across every suspension point. The original coroutine
	/// body is never replaced — only its stream is isolated.
	///
	/// Before the wrapped coroutine may consume any Random it holds until the
	/// guest's world params are applied (a layer switch generates before the
	/// host's new params arrive), then resets the stream to the captured
	/// baseline — BOTH sides generate from the state captured at the host's
	/// run-start entry (the click moment): everything consumed in between
	/// (transition, scene loading) is overwritten, so both generation streams
	/// start from the same state. The reset and the coroutine launch happen in
	/// the same coroutine step — no frame boundary, nothing can consume Random
	/// in between. Host/solo apply synchronously in the prefix, so the hold
	/// never engages.
	/// </summary>
	public static IEnumerator Wrap(WorldGeneration world, IEnumerator generateWorld, IPatchBridge adapter)
	{
		var wasGenerating = world.generatingWorld;
		var completed = false;
		// Chunk instantiation lowers this flag. Keep it set from the start
		// of the wrapper so the old body's floor position cannot trigger
		// gameplay while generation waits for its new baseline.
		world.generatingWorld = true;
		try
		{
			while (!adapter.EnsureGuestWorldParams())
			{
				yield return null;
			}

			// Drive resets the stream in the same coroutine step as the first native read.
			_segments = 0;
			_generation = Random.state;
			IsActive = true;
			try
			{
				GeneratedStructureBodies.Begin();
				GeneratedTrapHeight.Begin();
				yield return Drive(generateWorld, adapter, resetFirst: true);
				completed = true;
			}
			finally
			{
				GeneratedElders.Release(completed && adapter.IsSessionActive && !adapter.IsHostMode);
				GeneratedStructureBodies.Release();
				GeneratedTrapHeight.End();
				SeededObjectStarts.EndLayer();
				_layer = null;
				_genStates.Clear();
				IsActive = false;
			}
		}
		finally
		{
			if (!completed && world != null)
			{
				world.generatingWorld = wasGenerating;
			}
		}

		Log?.Invoke($"[GenStream] done — {_segments} segments.");
	}
}
