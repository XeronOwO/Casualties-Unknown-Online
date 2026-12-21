using System;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Converts the native enemy health value to the replicated domain. Native
/// overkill can leave a finite negative value during its death transition;
/// the shared state represents that as zero. Non-finite values remain invalid
/// so the kernel's validation still exposes corrupted state.
/// </summary>
internal static class EnemyNativeHealth
{
	internal static float ToSynchronizedValue(float value) =>
		float.IsNaN(value) || float.IsInfinity(value) ? value : Math.Max(0f, value);
}
