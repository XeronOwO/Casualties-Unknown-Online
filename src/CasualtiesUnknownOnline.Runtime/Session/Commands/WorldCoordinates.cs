using System;
using System.Globalization;
using CasualtiesUnknownOnline.Runtime.Protocol;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Signed cells are half-open in world space. Only the native grid has an offset.</summary>
internal readonly record struct WorldCoordinates(int Width, int Height)
{
	internal bool TryCell(NetVector2 point, out (int X, int Y) cell)
	{
		cell = default;
		var left = -(Width / 2);
		var bottom = -(Height / 2);
		if (!float.IsFinite(point.X) || !float.IsFinite(point.Y)
			|| point.X < left || point.Y < bottom || point.X >= Width + left || point.Y >= Height + bottom)
		{
			return false;
		}

		cell = ((int)Math.Floor(point.X) - left, (int)Math.Floor(point.Y) - bottom);
		return true;
	}

	internal NetVector2 Center(int column, int row) =>
		new(column - Width / 2 + 0.5f, row - Height / 2 + 0.5f);

	internal static string CellText(NetVector2 point) =>
		FormattableString.Invariant($"{Math.Floor(point.X)} {Math.Floor(point.Y)}");

	internal static bool TryAxis(string token, float origin, out float value)
	{
		var relative = token.StartsWith("~", StringComparison.Ordinal);
		value = origin;
		if (token == "~")
		{
			return float.IsFinite(origin);
		}

		if (!float.TryParse(relative ? token.Substring(1) : token, NumberStyles.Float, CultureInfo.InvariantCulture, out var input))
		{
			return false;
		}

		value = relative ? origin + input : IsInteger(token) ? input + 0.5f : input;
		return float.IsFinite(value);
	}

	internal static string TeleportCommand(NetVector2 point) => $"/tp {Exact(point.X)} {Exact(point.Y)}";

	internal static string Exact(float value)
	{
		// Unity's Mono also needs nine significant digits for an exact float round trip.
		var text = value.ToString("G9", CultureInfo.InvariantCulture);
		return IsInteger(text) ? text + ".0" : text;
	}

	private static bool IsInteger(string token) =>
		token.IndexOf('.') < 0 && token.IndexOf('e') < 0 && token.IndexOf('E') < 0;
}
