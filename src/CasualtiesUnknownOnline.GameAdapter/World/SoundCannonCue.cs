using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>A cannon charges once. A relay must neither start the local damage timer nor play a second warning.</summary>
internal static class SoundCannonCue
{
	private static readonly ConditionalWeakTable<SoundCannon, object> Heard = [];

	internal static bool TryHear(SoundCannon cannon)
	{
		if (Heard.TryGetValue(cannon, out _))
		{
			return false;
		}
		Heard.Add(cannon, new object());
		return true;
	}

	internal static void Replay(Vector2 position)
	{
		var cannon = TrapEffectApplier.FindTrap<SoundCannon>(position);
		var camera = PlayerCamera.main;
		if (cannon == null || camera == null || camera.body == null || Traverse.Create(cannon).Field("spent").GetValue<bool>()
			|| Vector2.Distance(camera.body.transform.position, cannon.transform.position) >= cannon.maxDistance
			|| !TryHear(cannon))
		{
			return;
		}

		Sound.Play("sonarcharge", cannon.transform.position, true, false);
		camera.WarnSoundCannon(cannon.transform.position);
	}
}
