using System;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Keep a recently triggered coil on the native clock while another player can see it.</summary>
internal sealed class CoilCooldown : MonoBehaviour
{
	private static readonly Action<CoilScript> Render = AccessTools.MethodDelegate<Action<CoilScript>>(
		AccessTools.Method(typeof(CoilScript), "OnWillRenderObject"));
	private CoilScript _coil = null!;
	private int _lastFrame = -1;

	internal static void StartFor(CoilScript coil)
	{
		if (!coil.TryGetComponent<CoilCooldown>(out var clock))
		{
			clock = coil.gameObject.AddComponent<CoilCooldown>();
			clock._coil = coil;
		}
		clock.enabled = true;
	}

	// A native render and an offscreen tick can coincide when either camera moves.
	internal bool TakeFrame()
	{
		if (_lastFrame == Time.frameCount)
		{
			return false;
		}

		_lastFrame = Time.frameCount;
		return true;
	}

	private void LateUpdate()
	{
		if (_coil == null || _coil.cooldown <= 0f || PatchBridge.Impl is not { IsSessionActive: true })
		{
			enabled = false;
			return;
		}

		if (_coil.isActiveAndEnabled && Time.deltaTime > 0f && PatchBridge.WorldItemSimulation?.HasRemoteViewer(transform.position) == true)
		{
			Render(_coil);
		}
	}
}
