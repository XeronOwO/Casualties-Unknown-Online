using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal interface IModSettingsPage
{
	string T(string key);
	IReadOnlyList<ModListing> List();
	IReadOnlyList<OnlineUiRowModel> Build(ModListing mod);
	void SetStartup(string id, bool enabled);
	void Apply(OnlineUiIntent intent);
	bool IsTrusted(ModWebsite website);
	void Trust(ModWebsite website);
}
