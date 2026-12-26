using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal interface INativeGameplay
{
	bool TryApply(string name, IReadOnlyList<string> arguments);
	bool IsItem(string name);
	bool IsEntity(string name);
	IReadOnlyList<string> Category(string category);
	bool TryPlaceCategoryItem(string name, NetVector2 center);
	IReadOnlyList<string> ArgumentWords(string name, int index);
	int? MagazineCapacity(string prefab);
	int PlushieCount { get; }
}
