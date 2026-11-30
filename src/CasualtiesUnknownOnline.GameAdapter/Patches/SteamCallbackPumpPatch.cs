using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>The two Steamworks bindings read one native callback queue. While CUO is initialized,
/// its dispatcher must receive the lobby callbacks through the service it registered them with.</summary>
[HarmonyPatch(typeof(SteamManager), "Update")]
internal static class SteamCallbackPumpPatch
{
	private static bool Prefix() => PatchBridge.SteamCallbacks?.OwnsSteamCallbackPump != true;
}
