using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>The tile vocabulary is scoped by kind. An item and a tile can share an address.</summary>
internal interface ICommandBlockAccess : IResourceLocationSource
{
	bool TryResolve(ContentId id, out ushort block);
	ushort Read(int x, int y, bool background);
	void Write(DamagedBlock cell);
}
