using BepInEx;

namespace CasualtiesUnknownOnline.Music;

/// <summary>CUO binds the MP3 selector when it discovers the mod.</summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public sealed class MusicPlugin : BaseUnityPlugin
{
	private void Awake() => Logger.LogInfo("[Music] MP3 player integration loaded.");
}
