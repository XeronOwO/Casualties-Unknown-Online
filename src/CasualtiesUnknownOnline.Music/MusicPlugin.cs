using BepInEx;

namespace CasualtiesUnknownOnline.Music;

/// <summary>CUO binds the MP3 selector when it discovers the mod.</summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public sealed class MusicPlugin : BaseUnityPlugin
{
	// MusicMod installs the player integration only after startup selection.
}
