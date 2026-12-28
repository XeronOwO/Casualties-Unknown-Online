using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Optional frame-by-frame animation for a custom moodle icon. The DTO carries
/// ordered Unity resource paths only; the Game Adapter resolves the frames and
/// drives the vanilla moodle UI image. No Unity or game type crosses
/// Abstractions.
/// </summary>
public sealed class ModMoodleAnimation : IModMoodleAnimation
{
	/// <summary>
	/// Ordered native or <see cref="ModSprite.Embedded"/> paths of the animation frames. The first valid
	/// frame is also used as the static icon fallback.
	/// </summary>
	public List<string> FramePaths
	{
		get;
		set => field = value ?? [];
	} = [];

	/// <summary>Playback speed in frames per second. Must be positive.</summary>
	public float FramesPerSecond { get; set; } = 12f;

	/// <summary>When true, the frame sequence repeats; otherwise it stops on the last frame.</summary>
	public bool Loop { get; set; } = true;
}
