using System.Collections;
using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// PumpLoop starts in Start, while the generator can still be placing entities.
/// Advance its native delays and transfers only on a host with a finished grid.
/// </summary>
[HarmonyPatch(typeof(LifepodPump), "PumpLoop")]
internal static class LifepodPumpPatch
{
	private static IEnumerator Postfix(IEnumerator __result) =>
		PatchBridge.Impl is { IsSessionActive: true } ? RunOnHost(__result) : __result;

	private static IEnumerator RunOnHost(IEnumerator pump)
	{
		while (PatchBridge.Impl is { IsSessionActive: true, IsHostMode: true })
		{
			if (!FluidWorldSync.Ready)
			{
				yield return null;
				continue;
			}

			if (!pump.MoveNext())
			{
				yield break;
			}
			yield return pump.Current;
		}
	}
}
