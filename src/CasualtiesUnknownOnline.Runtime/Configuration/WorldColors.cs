namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>
/// Reassign a fraction of each channel's linear light. Every row is a convex combination and
/// each transfer pays for the next using the same amount of relative luminance. This fixes
/// the neutral axis and cannot widen the largest channel difference between two colours.
/// </summary>
internal static class WorldColors
{
	internal static (float R, float G, float B) Map(WorldPalette palette, float r, float g, float b)
	{
		const float red = 0.2126f;
		const float green = 0.7152f;
		const float blue = 0.0722f;

		switch (palette)
		{
			case WorldPalette.Violet:
				// Exchange red and blue, retaining enough blue to keep them distinct.
				const float exchange = 0.5f;
				return (r + (b - r) * (exchange * blue / red), g, b + (r - b) * exchange);
			case WorldPalette.Teal:
				// Cycle green into blue, blue into red, and red into green.
				const float cycle = 0.75f;
				return (r + (b - r) * (cycle * blue / red), g + (r - g) * (cycle * blue / green), b + (g - b) * cycle);
			default:
				return (r, g, b);
		}
	}
}
