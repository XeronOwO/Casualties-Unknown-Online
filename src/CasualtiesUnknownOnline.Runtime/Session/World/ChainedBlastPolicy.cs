namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The host reports a separate event for a native MineScript.OnDestroy effect. A member
/// skips the callback and only presents the host's result, including for a chained death.
/// </summary>
public static class ChainedBlastPolicy
{
	/// <summary>The mine's own firing line (<c>MineScript.cs</c>'s <c>0.5f</c>); a mine below it explodes on destroy.</summary>
	public const float FiringLine = 0.5f;

	public static bool ShouldReport(bool nativeRan, float health, bool alreadyExploded) =>
		nativeRan && health < FiringLine && !alreadyExploded;
}
