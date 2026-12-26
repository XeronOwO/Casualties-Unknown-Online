using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;
using VirtualInput = CasualtiesUnknownOnline.GameAdapter.Acceptance.VirtualInput;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>Places the acceptance player's hand on the roll and stages the attack edge for the game's own input read.</summary>
public static class BandageHandDrive
{
	private static readonly Queue<string> UpdateTrace = new();
	private static bool _pressPending;
	private static bool _fullRoll;
	private static KeyCode _attack;
	private static float _radius;
	private static float _step;

	internal static bool Active { get; private set; }

	internal static float Angle { get; private set; }

	internal static int Frames { get; private set; }

	internal static string UpdateTraceText
	{
		get
		{
			lock (UpdateTrace)
			{
				return string.Join(";", UpdateTrace);
			}
		}
	}

	internal static void Install(Harmony harmony)
	{
		harmony.Patch(AccessTools.Method(typeof(BandageMinigame), nameof(BandageMinigame.PhysicsUpdate)),
			prefix: new HarmonyMethod(typeof(BandageHandDrive), nameof(BeforePhysicsUpdate)));
		harmony.Patch(AccessTools.Method(typeof(MinigameBase), nameof(MinigameBase.UpdateHandVisuals)),
			prefix: new HarmonyMethod(typeof(BandageHandDrive), nameof(BeforeHandVisuals)),
			postfix: new HarmonyMethod(typeof(BandageHandDrive), nameof(AfterHandVisuals)));
	}

	public static void Start(float radius, float step)
	{
		Stop();
		VirtualInput.Install(out _);
		VirtualInput.ClearButtons();
		_attack = KeyBinds.GetBind("attack");
		_radius = radius;
		_step = step;
		Angle = 0f;
		Frames = 0;
		lock (UpdateTrace)
		{
			UpdateTrace.Clear();
		}

		_pressPending = true;
		Active = true;
	}

	public static void StartFull(float radius, float step)
	{
		Start(radius, step);
		_fullRoll = true;
	}

	public static void Stop()
	{
		if (Active)
		{
			Active = false;
			_fullRoll = false;
			VirtualInput.ReleaseKey(_attack);
		}
	}

	private static void BeforeHandVisuals(MinigameBase __instance)
	{
		if (!Active || !_pressPending || __instance.currentMinigame is not BandageMinigame bandage)
		{
			return;
		}

		// Physics has finished for this frame. The next native calls read the press and check the dot
		// between the hand and roll. Stage both here so no other frame can consume the edge first.
		PlaceHand(__instance, bandage.bandageAngle);
		VirtualInput.PressKeyInCurrentFrame(_attack);
		_pressPending = false;
	}

	private static void BeforePhysicsUpdate(BandageMinigame __instance)
	{
		if (!Active || !__instance.holdingBandage || (__instance.didWrap && !_fullRoll))
		{
			return;
		}

		// The native finish requires the roll to pass 350 degrees before the hand comes around to 0.
		var roll = __instance.bandageAngle;
		var angle = roll > 350f ? 5f : Mathf.Min(roll + _step, 355f);
		PlaceHand(MinigameBase.main, angle);
		Frames++;
	}

	private static void PlaceHand(MinigameBase body, float angle)
	{
		Angle = angle;
		var radians = angle * Mathf.Deg2Rad;
		body.handPos = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * _radius;
		body.handVelocity = Vector2.zero;
	}

	private static void AfterHandVisuals(MinigameBase __instance)
	{
		if (!Active || __instance.currentMinigame is not BandageMinigame bandage)
		{
			return;
		}

		lock (UpdateTrace)
		{
			UpdateTrace.Enqueue(Time.frameCount.ToString(CultureInfo.InvariantCulture)
				+ "=" + (__instance.handClicking ? "c1" : "c0") + (__instance.handStartedClicking ? "s1" : "s0")
				+ (bandage.holdingBandage ? "h1" : "h0"));
			while (UpdateTrace.Count > 64)
			{
				UpdateTrace.Dequeue();
			}
		}
	}
}
