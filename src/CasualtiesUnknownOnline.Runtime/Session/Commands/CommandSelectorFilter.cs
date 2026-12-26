using System;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Content;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Parsed selector filters from a Minecraft-style bracketed selector
/// (<c>@a[type=player,id=2401,distance=10..20,limit=1,sort=nearest]</c>).
/// Unknown keys fail the parse so a typo does not silently expand to everyone.
/// </summary>
internal sealed record CommandSelectorFilter(
	string? Type,
	int? Kind,
	string? Name,
	ulong? Id,
	float? DistanceMin,
	float? DistanceMax,
	int? Limit,
	SelectorSort Sort)
{
	public static CommandSelectorFilter None { get; } = new(null, null, null, null, null, null, null, SelectorSort.None);

	// Native body indices in CharacterIndex order. An unreported body never becomes index zero.
	internal static readonly string[] Kinds = ["exp", "milky", "dune"];

	internal bool Has(string key) => key switch
	{
		"type" => Type is not null,
		"kind" => Kind is not null,
		"id" or "name" => Id is not null || Name is not null,
		"distance" => DistanceMin is not null,
		"limit" => Limit is not null,
		"sort" => Sort != SelectorSort.None,
		_ => false,
	};

	public bool Matches(CommandSelectorResolver.Target target, NetVector2? origin)
	{
		if ((Type is not null && !IsTypeMatch(Type)) || (Kind.HasValue && Kind != target.SubjectIndex))
		{
			return false;
		}

		if ((Id is { } id && id != target.SteamId) || (Name is not null && !CommandMemberTargets.SameName(target.DisplayName ?? "", Name)))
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
			|| string.Equals(type, BuiltInResourceLocationSource.PlayerAddress, StringComparison.OrdinalIgnoreCase);

	private static float DistanceSquared(NetVector2 a, NetVector2 b)
	{
		var dx = a.X - b.X;
		var dy = a.Y - b.Y;
		return (dx * dx) + (dy * dy);
	}
}
