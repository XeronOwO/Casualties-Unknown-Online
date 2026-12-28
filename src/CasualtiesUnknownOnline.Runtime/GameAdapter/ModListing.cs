using System;
using System.Reflection;
using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal sealed record ModListing(string Id, string Name, string Description, Assembly Assembly,
	string? Icon, ModWebsite? Website, bool HasSettings, bool IsFramework = false)
{
	internal bool Matches(string keyword) =>
		Id.Contains(keyword.Trim(), StringComparison.OrdinalIgnoreCase)
		|| Name.Contains(keyword.Trim(), StringComparison.OrdinalIgnoreCase);
}
