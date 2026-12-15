using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal static class MineStateActions
{
	private static readonly AccessTools.FieldRef<MineScript, bool> Pressed = AccessTools.FieldRefAccess<MineScript, bool>("pressed");
	private static readonly AccessTools.FieldRef<MineScript, bool> Exploded = AccessTools.FieldRefAccess<MineScript, bool>("exploded");

	internal static bool IsPressed(MineScript mine) => Pressed(mine);
	internal static bool IsExploded(MineScript mine) => Exploded(mine);
	internal static bool CanPress(MineScript mine) => !Pressed(mine) && !Exploded(mine) && mine.build.health >= ChainedBlastPolicy.FiringLine;

	internal static bool MarkConsumed(MineScript mine)
	{
		var alreadyConsumed = Exploded(mine);
		Exploded(mine) = true;
		return !alreadyConsumed;
	}

	/// <summary>Set the native latch before presentation so the next local collision cannot press it again.</summary>
	internal static TrapActionOutcome ApplyPress(MineScript mine)
	{
		if (!CanPress(mine))
		{
			return TrapActionOutcome.AlreadyInState;
		}

		Pressed(mine) = true;
		mine.GetComponent<SpriteRenderer>().sprite = mine.pressedSprite;
		Sound.Play("mine", mine.transform.position, false, true, null, 1f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}
}
