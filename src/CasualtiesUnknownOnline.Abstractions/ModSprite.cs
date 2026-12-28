using System;
using System.Globalization;
using System.Linq;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>References to PNG sprites embedded in the registering mod's assembly.</summary>
public static class ModSprite
{
	private const string Prefix = "embedded:";

	/// <summary>
	/// Use the manifest resource name, including its extension, and an integer scale
	/// from 1 through 1024. Supply the returned string in a sprite path or moodle icon.
	/// </summary>
	public static string Embedded(string resourceName, int pixelsPerUnit = 16)
	{
		if (!ValidName(resourceName))
		{
			throw new ArgumentException("Expected a logical resource name of 1 to 240 characters.", nameof(resourceName));
		}
		if (pixelsPerUnit is < 1 or > 1024)
		{
			throw new ArgumentOutOfRangeException(nameof(pixelsPerUnit));
		}

		return Prefix + pixelsPerUnit.ToString(CultureInfo.InvariantCulture) + ":" + resourceName;
	}

	/// <summary>Reads an embedded reference without loading an assembly or accessing the file system.</summary>
	public static bool TryParseEmbedded(string? path, out string resourceName, out int pixelsPerUnit)
	{
		resourceName = "";
		pixelsPerUnit = 0;
		if (path is null || !path.StartsWith(Prefix, StringComparison.Ordinal))
		{
			return false;
		}

		var split = path.IndexOf(':', Prefix.Length);
		if (split <= Prefix.Length || split > Prefix.Length + 4
			|| !int.TryParse(path[Prefix.Length..split], NumberStyles.None, CultureInfo.InvariantCulture, out var scale)
			|| scale is < 1 or > 1024 || !ValidName(path[(split + 1)..]))
		{
			return false;
		}

		resourceName = path[(split + 1)..];
		pixelsPerUnit = scale;
		return true;
	}

	private static bool ValidName(string name) =>
		!string.IsNullOrWhiteSpace(name) && name.Length <= 240
		&& !name.Any(c => c is ':' or '/' or '\\' || char.IsControl(c));
}
