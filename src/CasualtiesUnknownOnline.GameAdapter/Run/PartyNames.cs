using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Localization;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>Number duplicates across the entire roster, even after one of them has finished.</summary>
internal static class PartyNames
{
	internal static string[] MissingNames(IEnumerable<(ulong Player, string Name, bool Pending)> seats, ulong local, ulong host, ILocalizationService text)
	{
		var rows = seats.Select((row, index) => (Row: row, Seat: index + 1,
			Name: DisplayName(row.Name, text.T("character.member")))).ToArray();
		return rows.Where(x => x.Row.Pending).Select(x =>
		{
			var name = rows.Count(r => r.Name == x.Name) > 1 ? $"{x.Name} #{x.Seat}" : x.Name;
			if (x.Row.Player == local)
			{
				return $"{name} ({text.T("character.you")})";
			}
			return x.Row.Player == host ? $"{name} ({text.T("character.host")})" : name;
		}).ToArray();
	}

	internal static string DisplayName(string name, string fallback)
	{
		var plain = new string(name.Where(c => !char.IsControl(c) && c is not '\u2028' and not '\u2029')
			.ToArray()).Trim().Replace('<', '＜').Replace('>', '＞');
		if (plain.Length == 0)
		{
			return fallback;
		}
		var letters = StringInfo.ParseCombiningCharacters(plain);
		return letters.Length <= 24 ? plain : plain.Substring(0, letters[16]) + "…" + plain.Substring(letters[letters.Length - 7]);
	}
}
