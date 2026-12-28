using System;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Bounds of a teammate's visible body in top-left screen coordinates.</summary>
public readonly record struct RemoteScreenTarget(ulong SteamId, float Left, float Top, float Right, float Bottom)
{
	public float X => (Left + Right) * 0.5f;
	public float Y => (Top + Bottom) * 0.5f;

	public bool TryClip(float width, float height, out RemoteScreenTarget visible)
	{
		visible = new RemoteScreenTarget(SteamId, Math.Max(0, Left), Math.Max(0, Top), Math.Min(width, Right), Math.Min(height, Bottom));
		return visible.Left < visible.Right && visible.Top < visible.Bottom;
	}

	internal bool Contains(float x, float y) => x >= Left && x < Right && y >= Top && y < Bottom;
}
