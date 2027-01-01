using System;
using System.Globalization;
using System.Linq;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Acceptance;

/// <summary>
/// The console, online hotkeys, cue, inventory release and amount picker read their bindings outside PlayerCamera.HandleInput.
/// </summary>
internal static class CueInputPatch
{
	internal static string Install(Harmony harmony) => string.Join(" | ",
		Patch(harmony, typeof(ConsoleScript), "HandleConsoleActiveState"),
		Patch(harmony, typeof(ConsoleScript), "HandleBinds"),
		Patch(harmony, typeof(ConsoleScript), "Update"), // native free-camera arrow keys
		Patch(harmony, AccessTools.TypeByName("CasualtiesUnknownOnline.OnlineUiHost"), "HotkeyPressed"),
		Patch(harmony, AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.OnlineUi.NativeKeybinds"), "Read"),
		// During chip surgery the native movement lock returns before the inventory binding.
		Patch(harmony, AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == "CasualtiesCraft")
			?.GetType("CasualtiesCraft.SurgeryPose+InventoryBinding"), "Postfix"),
		Patch(harmony, typeof(PlayerCamera), "HandleWhileDragging"),
		Patch(harmony, AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.Patches.PlayerCameraDragGiveOpenPatch"), "Prefix"),
		Patch(harmony, AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.DragUseCueTracker"), "Update"),
		Patch(harmony, AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.DragGiveTargetResolver"), "Interaction"),
		Patch(harmony, AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.Patches.RemoteLiquidTransferPanel"), "Capture"),
		Patch(harmony, typeof(LiquidTransfer), "Update"));

	private static string Patch(Harmony harmony, Type? type, string name)
	{
		var label = (type?.Name ?? "missing type") + "." + name;
		var method = type == null ? null : AccessTools.Method(type, name);
		if (method == null)
		{
			return label + ": no method on this build";
		}

		try
		{
			InputQueryPatches.ResetReplacementCount();
			harmony.Patch(method, transpiler: new HarmonyMethod(typeof(InputQueryPatches), nameof(InputQueryPatches.TranspileKeyReads)));
			return label + ": patched, "
				+ InputQueryPatches.TakeReplacementCount().ToString(CultureInfo.InvariantCulture)
				+ " call(s) replaced";
		}
		catch (Exception exception)
		{
			return label + ": FAILED " + exception.GetType().Name + ": " + exception.Message;
		}
	}
}
