namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>The native turret starts its warning at zero on screen or at minus half a second off screen.</summary>
internal static class TurretReplayTimeline
{
	/// <summary>timeSinceFired at the WARNING — the fire skin/lamp must stay dark.</summary>
	internal const float WarningTimeSinceFired = 3f;

	/// <summary>timeSinceFired at the FIRING moment — the skin/lamp light together with the shot visuals.</summary>
	internal const float FiringTimeSinceFired = 0f;

	/// <summary>The warning-to-shot delay — the trigger side's beepTime firing moment.</summary>
	internal const float ShotDelaySeconds = 0.5f;

	/// <summary>The game's reload — a peer in range is beeped but not shot during it (TurretScript.cs:30-53).</summary>
	internal const float ReloadSeconds = 15f;

	internal const float RayLength = 200f;

	// Preserve the native close-range cue. A shot is still audible past
	// the local targeting area, fading to silence at the end of its ray.
	internal static float VolumeAt(float distance)
	{
		const float fullVolume = 32f;
		return distance is >= 0f and < RayLength
			? distance <= fullVolume ? 1f : (RayLength - distance) / (RayLength - fullVolume)
			: 0f;
	}

	/// <summary>One warning event's state transition: the written timeSinceFired + the consumed flags.</summary>
	internal static (float TimeSinceFired, bool DidShoot, bool DidBeep, float ShotDelay) OnWarning(byte extra = 0) =>
		(WarningTimeSinceFired, true, true, extra == 1 ? 2 * ShotDelaySeconds : ShotDelaySeconds);

	internal static byte EncodeWarning(float beepTime) => beepTime < 0f ? (byte)1 : (byte)0;
}
