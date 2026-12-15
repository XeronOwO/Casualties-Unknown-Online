using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal static class MineStateActions
{
	private static readonly AccessTools.FieldRef<MineScript, bool> Pressed = AccessTools.FieldRefAccess<MineScript, bool>("pressed");
	private static readonly AccessTools.FieldRef<MineScript, bool> Exploded = AccessTools.FieldRefAccess<MineScript, bool>("exploded");

	internal static bool IsPressed(MineScript mine) => Pressed(mine);
	internal static bool IsExploded(MineScript mine) => Exploded(mine);
	internal static bool CanPress(MineScript mine) => !Pressed(mine) && !Exploded(mine) && mine.build.health >= ChainedBlastPolicy.FiringLine;

	// Live positions and snapshot cell centres name the same cell. Never consume a neighbouring mine.
	internal static MineScript? Find(Vector2 position)
	{
		var cell = EntityPosition.FromWorld(position.x, position.y);
		MineScript? closest = null;
		var distance = float.PositiveInfinity;
		foreach (var mine in Object.FindObjectsOfType<MineScript>())
		{
			Vector2 point = mine.transform.position;
			var candidate = (point - position).sqrMagnitude;
			if (candidate < distance && EntityPosition.FromWorld(point.x, point.y) == cell)
			{
				closest = mine;
				distance = candidate;
			}
		}

		return closest;
	}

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
