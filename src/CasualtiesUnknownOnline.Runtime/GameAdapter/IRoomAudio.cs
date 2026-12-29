using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal interface IRoomAudio
{
	void Tick(ModKeybind talk, bool editing);
}
