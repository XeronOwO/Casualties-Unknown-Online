using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>The native world write seam, independent of the command vocabulary and mod catalog.</summary>
internal interface IWorldBlockWritePort
{
	void Write(DamagedBlock cell);
}
