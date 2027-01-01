using CasualtiesUnknownOnline.GameState.Domains.World;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal interface INativeGameplay
{
	bool TryApply(string name, IReadOnlyList<string> arguments);
	bool TryReplayExplosion(IReadOnlyList<string> arguments);
	bool IsItem(string name);
	bool IsEntity(string name);
	IReadOnlyList<string> Category(string category);
	NetVector2 CategoryDropPoint(NetVector2 center);
	IReadOnlyList<string> ArgumentWords(string name, int index);
	int? MagazineCapacity(string prefab);
	int PlushieCount { get; }
	string ModifierTitle(int index);
	LayerModifierChange? PlanModifier(int index, bool enabled, ulong revision);
}
