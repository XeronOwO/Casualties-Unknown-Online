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
/// The fix is isolation, not a seed: Wrap() runs the game's own GenerateWorld
/// coroutine and snapshots Random.state around every
/// suspension, so the generation stream advances purely from generation code.
/// Nested coroutines (e.g. WorldGenerateTerrain → WorldGenerateStructures,
/// WorldGeneration.cs:2819) are driven recursively and need no wrapping of
/// their own — their random consumption is a natural continuation of the
/// outer segment.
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

	/// <summary>The random stream state at the most recent segment start. The
	/// layer-modifier decision (ApplyLayerModifiers, WorldGeneration.cs:5185)
	/// runs AFTER the FINAL segment restore — no further save/restore pair
	/// exists there, so the world's frame-level draws between that restore and
	/// the decision leak into the public stream per-side (frame-rate dependent;
	/// observed 123-151 ms windows at 10-20 fps). Rewinding the decision to
	/// this state makes the roll a pure function of the segment start, which is
	/// fingerprint-identical on every side.</summary>
	internal static Random.State? LastSegmentStart { get; private set; }

	/// <summary>True while a wrapped generation is driving — the window in which the placement probe
	/// records what the generator placed (see <c>WorldGenPlacementProbePatch</c>).</summary>
	internal static bool IsActive { get; private set; }

	private static void Save()
	{
		_genStates.Push(Random.state);
		_segments++;
		_lastSavedHex = StateHex();
		LastSegmentStart = Random.state;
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
	/// whole, never driven frame by frame, and it is not a generation segment — its frames must
	/// not move the recorded segment start the layer-modifier replay rewinds to. Plain yields
	/// (null, WaitForSeconds) seal the stream: the state is restored before the sub-coroutine
	/// resumes.
	/// </summary>
	private static IEnumerator Drive(IEnumerator sub, IPatchBridge adapter, bool resetFirst)
	{
		if (resetFirst)
		{
			// First MoveNext of the TOP-level drive: reset the stream
			// immediately before the first generation segment consumes any
			// Random. The reset and the first consumption share one coroutine
			// step — no frame boundary — so whatever the scene consumed in
			// between (a nested-coroutine launch is NOT same-stack in Unity 5.6)
			// is overwritten. Nested drives continue the stream and must not
			// reset (their consumption is the outer segment's continuation).
			adapter.ResetGenStreamToBaseline();
		}

		while (sub.MoveNext())
		{
			var current = sub.Current;
			var nested = current as IEnumerator;
			var kind = GenerationYield.Classify(nested is not null, current is CustomYieldInstruction);
			if (kind == GenerationYield.Kind.Nested)
			{
				var nestedBefore = StateHex();
				// The borders and the chip are launched as nested coroutines whose body
				// runs in ONE step (neither yields internally before it ends, except the
				// chip's own yield break), so the outer segment (the `yield return null`
				// after them) records their joint consumption as one number. Bracket
				// each launch as its own segment so the measured split can name the
				// step that produced it (2026-11-14: segments 16->17 differ by eight
				// bytes while the borders/chip have no segment of their own).
				var nestedName = nested!.GetType().Name;
				var ownSegment = IsGenerationStage(nestedName);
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
				// The engine polls the wait and resumes us once it is satisfied — one boundary for the
				// whole wait. The stream is still sealed across it (frame consumers advance the public
				// stream meanwhile), but the wait is NOT a segment: the recorded start stays the last
				// state the generation itself produced.
				var state = Random.state;
				yield return current;
				Random.state = state;
				continue;
			}

			_activeFrame = sub.GetType().Name;
			Save();
			yield return current;
			Restore();
		}
	}

	/// <summary>
	/// The two nested coroutines whose whole body runs in one step (no internal
	/// yield before it ends) and therefore have no segment of their own in the
	/// strapped log: the world borders and the chip. Their launch is bracketed
	/// so the split between the terrain segments and the `yield return null`
	/// after them can be attributed to one of the two.
	/// </summary>
	private static bool IsGenerationStage(string nestedTypeName)
	{
		return nestedTypeName.Contains("WorldGenerateWorldBorders")
			|| nestedTypeName.Contains("WorldPlaceChip");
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
			LastSegmentStart = null;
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
				GeneratedStructureBodies.Release();
				GeneratedTrapHeight.End(completed);
				LastSegmentStart = null;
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
