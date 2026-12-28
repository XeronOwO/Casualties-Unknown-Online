using BepInEx;
using BepInEx.Bootstrap;

namespace CasualtiesUnknownOnline.RecursiveCrafting;

/// <summary>
/// When CUO is installed, only the selected CUO entry may patch the recipe panel.
/// The soft dependency gives the chainloader a reliable order for the standalone path.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency("CasualtiesUnknownOnline", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class RecursiveCraftingPlugin : BaseUnityPlugin
{
	private void Awake()
	{
		if (!Chainloader.PluginInfos.ContainsKey("CasualtiesUnknownOnline"))
		{
			Logger.LogInfo(CraftingPanelInstaller.Ensure()
				? "[Recursive] standalone recipe panel installed."
				: "[Recursive] standalone recipe panel failed to install.");
		}
	}
}
