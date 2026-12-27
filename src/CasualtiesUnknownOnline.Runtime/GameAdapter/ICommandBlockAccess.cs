using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Content;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>The tile vocabulary is scoped by kind. An item and a tile can share an address.</summary>
internal interface ICommandBlockAccess : IResourceLocationSource, IWorldBlockWritePort
{
	bool TryResolve(ContentId id, out ushort block);
	ushort Read(int x, int y, bool background);
}
