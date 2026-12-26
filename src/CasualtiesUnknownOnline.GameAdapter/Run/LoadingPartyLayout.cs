using System;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>
/// Both sets of native portraits fill a 320 by 180 image. The seated figure occupies
/// about 76 by 54 pixels near the lower left. Place its feet, not the transparent frame.
/// </summary>
internal static class LoadingPartyLayout
{
	internal const float FootX = 56f;
	internal const float FootY = 152f;

	internal static (float X, float Y, float Scale, bool Mirror) Seat(int index, int count, bool pod)
	{
		var width = pod ? 108f : 288f;
		var height = pod ? 90f : 108f;
		var columns = (int)Math.Ceiling(Math.Sqrt(count * width * 54f / (height * 76f)));
		columns = Math.Min(count, Math.Max(pod ? 3 : 4, columns));
		var rows = (count + columns - 1) / columns;
		var scale = Math.Min(1f, Math.Min(width / (columns * 76), height / (rows * 54)));
		var row = index / columns;
		var inRow = Math.Min(columns, count - row * columns);
		var column = index % columns;
		var center = pod ? FootX : Math.Min(160f, FootX + (inRow - 1) * 40f * scale);
		var x = center + (column - (inRow - 1) / 2f) * 76f * scale;
		return (x, FootY - row * 54f * scale, scale, column >= (inRow + 1) / 2);
	}
}
