using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Pixel runs on the marker's local grid. The target is the origin and positive Y points up.</summary>
internal static class LocationPingArt
{
	internal const int Pitch = 3;
	internal readonly record struct Run(int Left, int Bottom, int Width, char Ink);

	private static readonly string[] Corner =
	[
		".#####",
		"#*+++#",
		"#+####",
		"#+#...",
		"#+#...",
		"###...",
	];

	private static readonly string[] Pointer =
	[
		"####....####",
		"#**##..##**#",
		"##++####++##",
		".##++**++##.",
		"..##++++##..",
		"...##++##...",
		"....####....",
	];

	private static readonly string[] Warning =
	[
		".####.",
		"#****#",
		"#*!!+#",
		"#*!!+#",
		"##!!##",
		".#!!#.",
		".####.",
		"......",
		".####.",
		".#**#.",
		".####.",
	];

	private static readonly Run[][] Frames = BuildFrames();

	// The nameplate's bearing arrow is unchanged. At the edge the ping has its
	// own outward arrow, so the symbol moves into the otherwise empty aperture.
	internal static ReadOnlySpan<Run> Frame(bool urgent, bool edge, int step) =>
		Frames[(urgent ? 6 : 0) + (edge ? 3 : 0) + step];

	internal static int Step(float phase) => phase < 0.16f ? 2 : phase < 0.34f ? 1 : 0;

	private static Run[][] BuildFrames()
	{
		var frames = new Run[12][];
		for (var i = 0; i < frames.Length; i++)
		{
			var urgent = i >= 6;
			var edge = i % 6 >= 3;
			var step = i % 3;
			const int extent = 10;
			var runs = new List<Run>();
			for (var corner = 0; corner < 4; corner++)
			{
				Stamp(runs, Corner, -extent - step, extent, (corner & 1) != 0, (corner & 2) != 0);
			}
			var symbol = urgent ? Warning : Pointer;
			Stamp(runs, symbol, -symbol[0].Length / 2, edge ? (symbol.Length + 1) / 2 : urgent ? 16 : 14);
			frames[i] = runs.ToArray();
		}
		return frames;
	}

	private static void Stamp(List<Run> runs, string[] pixels, int left, int top, bool mirrorX = false, bool mirrorY = false)
	{
		for (var y = 0; y < pixels.Length; y++)
		{
			var row = pixels[y];
			for (var x = 0; x < row.Length;)
			{
				var first = x;
				var ink = row[x++];
				while (x < row.Length && row[x] == ink)
				{
					x++;
				}
				if (ink != '.')
				{
					runs.Add(new Run(mirrorX ? -left - x : left + first, mirrorY ? y - top : top - y - 1, x - first, ink));
				}
			}
		}
	}
}
