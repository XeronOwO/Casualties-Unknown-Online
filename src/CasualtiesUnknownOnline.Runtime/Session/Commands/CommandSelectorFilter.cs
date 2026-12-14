using System;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Parsed selector filters from a Minecraft-style bracketed selector
/// (<c>@a[type=player,name=John,distance=10..20,limit=1,sort=nearest]</c>).
/// Unknown keys fail the parse so a typo does not silently expand to everyone.
/// </summary>
internal sealed record CommandSelectorFilter(
	string? Type,
	string? Name,
	float? DistanceMin,
	float? DistanceMax,
	int? Limit,
	SelectorSort Sort)
{
	public static CommandSelectorFilter None { get; } = new(null, null, null, null, null, SelectorSort.None);
	internal bool Has(string key) => key switch
	{
		"type" => Type is not null,
		"name" => Name is not null,
		"distance" => DistanceMin is not null,
		"limit" => Limit is not null,
		"sort" => Sort != SelectorSort.None,
		_ => false,
	};

	public bool Matches(CommandSelectorResolver.Target target, NetVector2? origin)
	{
		if (Type is not null && !IsTypeMatch(Type))
		{
			return false;
		}

		// An ID must select only its owner, even if another player uses that number as their name.
		if (Name is not null && (ulong.TryParse(Name, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
			? target.SteamId != id : !string.Equals(target.DisplayName?.Trim(), Name, StringComparison.OrdinalIgnoreCase)))
		{
			return false;
		}

		if (DistanceMin is not null || DistanceMax is not null)
		{
			var originPosition = origin ?? NetVector2.Zero;
			var distance = (float)Math.Sqrt(DistanceSquared(originPosition, target.Position));
			var min = DistanceMin ?? 0f;
			var max = DistanceMax ?? float.PositiveInfinity;
			if (distance < min || distance > max)
			{
				return false;
			}
		}

		return true;
	}

	internal static bool IsTypeMatch(string type) =>
		string.Equals(type, "player", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(type, $"{ContentId.BuiltInNamespace}:player", StringComparison.OrdinalIgnoreCase);

	private static float DistanceSquared(NetVector2 a, NetVector2 b)
	{
		var dx = a.X - b.X;
		var dy = a.Y - b.Y;
		return (dx * dx) + (dy * dy);
	}
}
