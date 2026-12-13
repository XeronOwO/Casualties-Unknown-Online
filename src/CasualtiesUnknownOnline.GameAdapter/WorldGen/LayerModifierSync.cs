using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>
/// Use a queued host result at the native draw. Later snapshots only correct a different result.
/// </summary>
internal sealed class LayerModifierSync(IItemControl items, ILogger<LayerModifierSync> log)
{
	private readonly IItemControl _items = items;
	private readonly ILogger<LayerModifierSync> _log = log;

	/// <summary>The modifier currently applied on this side (-1 = none).</summary>
	private int _applied = -1;

	/// <summary>Null means no snapshot. A host draw of -1 explicitly gives the layer no modifier.</summary>
	private int? _pendingIndex;
	private byte[]? _pendingState;

	/// <summary>The native banner already names this draw. Keep it for comparison until the layer ends.</summary>
	private bool _localDecided;
	private int _localIndex = -1;
	private byte[]? _localState;

	private bool _lastGenerating;

	/// <summary>
	/// The two divergence diagnostics' repetition windows. Both are emitted per arriving
	/// snapshot, and a standing divergence sends the same values on every one of them: on a
	/// 10 Hz stream that is thousands of identical lines for one unchanged fact (batch
	/// `20261005-b` filled the member's log for minutes this way). The window keeps the
	/// diagnostic — first lines, then one summary when the pair finally changes — and the
	/// detector itself is untouched.
	/// </summary>
	private readonly LogRepetitionGuard _baselineLog = new(suppressAfter: 3);
	private readonly LogRepetitionGuard _indexLog = new(suppressAfter: 3);

	/// <summary>The (local, host) baseline pair the last snapshot reported, as key text — a change flushes the window.</summary>
	private string? _baselineKey;

	private string? _indexKey;

	internal void BindToSession()
	{
		_items.WorldItemsSnapshotReceived += OnItemSnapshot;
		_items.ItemSnapshotReceived += OnItemSnapshot;
	}

	internal void Unbind()
	{
		_items.WorldItemsSnapshotReceived -= OnItemSnapshot;
		_items.ItemSnapshotReceived -= OnItemSnapshot;
		ClearDraw();
		_lastGenerating = false;

		// The session is over: say what the standing divergence cost before the windows go, exactly
		// as the item pump's own unbind does — a bound that swallowed silently would hide the very
		// divergence the detector exists to raise.
		FlushRepeat(_baselineLog, _baselineKey, "[LayerMod] baseline divergence — {Count} identical line(s) suppressed when the session ended.");
		FlushRepeat(_indexLog, _indexKey, "[LayerMod] index disagreement — {Count} identical line(s) suppressed when the session ended.");
		_baselineKey = null;
		_indexKey = null;
		_baselineLog.Clear();
		_indexLog.Clear();
	}

	internal (int Index, byte[]? State) ResolveGuestDraw(int index, byte[] initializationState)
	{
		ResetOnGenerationEdge(HarmonyTraverse.IsGenerating());
		_localDecided = true;
		_localIndex = index;
		_localState = initializationState;
		var host = _pendingIndex;
		var state = _pendingState;
		_pendingIndex = null;
		_pendingState = null;
		_applied = LayerModifierDecide.AtNativeDraw(index, host);
		return (_applied, state);
	}

	private void ClearDraw()
	{
		_applied = -1;
		_localDecided = false;
		_localIndex = -1;
		_localState = null;
		_pendingIndex = null;
		_pendingState = null;
	}

	private void ResetOnGenerationEdge(bool generating)
	{
		if (generating && !_lastGenerating)
		{
			ClearDraw();

			// A new layer is a new pair: whatever the windows swallowed belongs to the
			// layer that is being left, and the log says so before the counters go.
			FlushRepeat(_baselineLog, _baselineKey, "[LayerMod] baseline divergence — {Count} identical line(s) suppressed for the layer just left.");
			FlushRepeat(_indexLog, _indexKey, "[LayerMod] index disagreement — {Count} identical line(s) suppressed for the layer just left.");
			_baselineKey = null;
			_indexKey = null;
			_baselineLog.Clear();
			_indexLog.Clear();
		}
		_lastGenerating = generating;
	}

	internal void Update()
	{
		var generating = HarmonyTraverse.IsGenerating();
		ResetOnGenerationEdge(generating);
		if (generating || _pendingIndex is not { } index)
		{
			return;
		}

		ApplyIndex(index, _pendingState);
	}

	private void OnItemSnapshot(IReadOnlyList<WorldItem> items, int layerModifierIndex, byte[]? layerModifierRandomState)
	{
		if (layerModifierIndex < 0 || layerModifierIndex > LayerModifier.availableModifiers.Length
			|| layerModifierRandomState is null || !RandomStateSerializer.IsValid(layerModifierRandomState))
		{
			return; // A completed draw (even a miss) always carries its state. An uninitialized projection has none.
		}

		ApplyIndex(layerModifierIndex - 1, layerModifierRandomState);
	}

	private void ApplyIndex(int index, byte[]? randomState)
	{
		var generating = HarmonyTraverse.IsGenerating();
		ResetOnGenerationEdge(generating);
		var decision = LayerModifierDecide.OnSnapshot(
			_localDecided, _localIndex, _localState, index, randomState, _applied, generating);

		if (decision.IndexDisagrees)
		{
			// Keyed on (snapshot, local): the pair IS the divergence. Repeats inside the
			// window report, a pair that changes reports again, and the flush says how many
			// identical lines the standing disagreement cost.
			var key = "index|" + index + "|" + _localIndex;
			if (key != _indexKey)
			{
				FlushRepeat(_indexLog, _indexKey, "[LayerMod] index disagreement — {Count} identical line(s) suppressed while it stood still.");
				_indexKey = key;
			}

			if (_indexLog.TryLog(key, key, out _))
			{
				_log.LogWarning("[LayerMod] snapshot index {Snapshot} disagrees with the local replay {Local} — applying the host's (authoritative).", index, _localIndex);
			}
		}

		if (decision.BaselineDiverged)
		{
			var local = FormatState(_localState);
			var host = FormatState(randomState);
			var key = local + "|" + host;
			if (key != _baselineKey)
			{
				FlushRepeat(_baselineLog, _baselineKey, "[LayerMod] baseline divergence — {Count} identical line(s) suppressed while the pair stood still.");
				_baselineKey = key;
			}

			if (_baselineLog.TryLog(key, key, out _))
			{
				_log.LogWarning(
					"[LayerMod] baseline divergence before Initialize, local {Local}, host {Host}.",
					local,
					host);
			}
		}

		// A newer snapshot can arrive between the end of generation and the next frame pump.
		_pendingIndex = null;
		_pendingState = null;
		switch (decision.Next)
		{
			case LayerModifierDecision.Action.Apply:
				RunInitialize(index, randomState);
				break;
			case LayerModifierDecision.Action.Pending:
				_pendingIndex = index; // applied by the pump once generation ends
				_pendingState = randomState;
				break;
		}

		// Drop = idempotent — the snapshot of the layer's own roll (already
		// applied via the local replay) or a periodic repeat.
	}

	/// <summary>The state a divergence line prints: hex, or <c>-</c> when the snapshot carried none.</summary>
	private static string FormatState(byte[]? state) =>
		state is null ? "-" : BitConverter.ToString(state).Replace("-", "");

	/// <summary>
	/// The divergence behind <paramref name="key"/> stopped repeating — say how many identical
	/// lines its window swallowed before the log forgets it. Silent when nothing was suppressed.
	/// </summary>
	private void FlushRepeat(LogRepetitionGuard guard, string? key, string message)
	{
		if (key is not null && guard.TryFlush(key, out var suppressed))
		{
			_log.LogWarning(message, suppressed);
		}
	}

	private void RunInitialize(int index, byte[]? restoreTo)
	{
		var world = WorldGeneration.world;
		if (world == null) // Unity object — ==
		{
			return;
		}

		var lightWasEnabled = world.specialLightEnable;
		if (_applied >= 0 && _applied != index)
		{
			var previous = LayerModifier.availableModifiers[_applied];
			previous.Disable(world);
			previous.active = false;
		}

		if (index >= 0)
		{
			Replay(world, LayerModifier.availableModifiers[index], restoreTo);
		}
		_applied = index;
		_log.LogInformation("[LayerMod] applied modifier {Index}.", index);

		// A correction after FinishWorldGeneration can change the light it already set.
		if (lightWasEnabled != world.specialLightEnable && WWMRLight.inst != null
			&& AccessTools.Field(typeof(WWMRLight), "light")?.GetValue(WWMRLight.inst) is Behaviour light && light != null)
		{
			light.enabled = world.biomeDepth == 9 || world.specialLightEnable;
		}

		if (world.loadingObject == null || !world.loadingObject.activeSelf)
		{
			var prefix = index < 0 ? "" : "<color=\"orange\">" + Locale.GetOther("layermodifier" + index) + "</color> ";
			var text = Locale.GetOther("layer") + " " + (world.biomeDepth + 1) + "\n" + prefix + world.biomeTitles[world.biomeDepth];
			PlayerCamera.main.DoAlert(text, true);
			var description = index < 0 ? null : Locale.GetOther("layermodifier" + index + "dsc");
			if (!string.IsNullOrEmpty(description))
			{
				PlayerCamera.main.StartCoroutine(PlayerCamera.main.DoAlertDelayed("<color=\"orange\">" + description + "</color>", false, 6f));
			}
		}
	}

	private static void Replay(WorldGeneration world, LayerModifier modifier, byte[]? restoreTo)
	{
		// A late snapshot must not rewind the player's ongoing random stream.
		var liveState = Random.state;
		try
		{
			if (restoreTo is not null)
			{
				Random.state = RandomStateSerializer.Deserialize(restoreTo);
			}

			GeneratedTrapHeight.ReplayModifier(modifier, world);
		}
		finally
		{
			Random.state = liveState;
		}

		modifier.active = true;
	}
}
