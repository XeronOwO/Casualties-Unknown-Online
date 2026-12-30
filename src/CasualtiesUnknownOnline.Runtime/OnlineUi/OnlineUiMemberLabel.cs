using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>
/// Builds display labels for the in-world member context menu from the projected
/// row data. Keeping label composition pure lets UI rendering consume localized
/// text without embedding formatting in Unity GUI code.
/// </summary>
public static class OnlineUiMemberLabel
{
	/// <summary>Keep a death marker visible even with a long display name.</summary>
	public const int MaxTitleChars = 28;

	private const string Ellipsis = "…";

	/// <summary>Resolve against the whole roster before a view filters by reach, sleep or overlap.</summary>
	internal static Dictionary<ulong, string> ForRoster(IEnumerable<ulong> peers, Func<ulong, string> displayName)
	{
		var names = new Dictionary<ulong, string>();
		var repeated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var id in peers)
		{
			if (names.ContainsKey(id))
			{
				continue;
			}

			var name = displayName(id).Replace('\r', ' ').Replace('\n', ' ').Trim();
			names.Add(id, name);
			if (!seen.Add(name) || name.Length == 0)
			{
				repeated.Add(name);
			}
		}

		if (repeated.Count > 0)
		{
			foreach (var id in names.Keys.ToArray())
			{
				var name = names[id];
				if (repeated.Contains(name))
				{
					var number = ShortId(id, names.Keys);
					names[id] = name.Length == 0 ? number : number + " " + name;
				}
			}
		}

		return names;
	}

	/// <summary>Keep a distinguishing part of the ID before a name that may be clipped.</summary>
	internal static string ShortId(ulong id, IEnumerable<ulong> peers)
	{
		var text = id.ToString(CultureInfo.InvariantCulture);
		var digits = Math.Min(4, text.Length);
		foreach (var peer in peers.Where(other => other != id))
		{
			var other = peer.ToString(CultureInfo.InvariantCulture);
			while (digits < text.Length && other.EndsWith(text.Substring(text.Length - digits), StringComparison.Ordinal))
			{
				digits++;
			}
		}
		return "#" + text.Substring(text.Length - digits);
	}

	/// <summary>
	/// Formats a member's context-menu title.
	/// </summary>
	/// <param name="displayName">The member's display name.</param>
	/// <param name="isDead">Whether the member's projected vitals show a dead body.</param>
	/// <param name="deadSuffix">The localized dead-state suffix to append when <paramref name="isDead"/> is true.</param>
	public static string FormatContextTitle(string displayName, bool isDead, string deadSuffix)
	{
		if (!isDead)
		{
			return displayName;
		}

		var budget = MaxTitleChars - deadSuffix.Length;
		if (budget < 1)
		{
			return deadSuffix;
		}

		if (displayName.Length <= budget)
		{
			return displayName + deadSuffix;
		}

		// Keep the marker, shorten the NAME: the suffix carries the state the player acts on, the name is what they already
		// know from the rest of the panel.
		return displayName.Substring(0, budget - Ellipsis.Length) + Ellipsis + deadSuffix;
	}
}
