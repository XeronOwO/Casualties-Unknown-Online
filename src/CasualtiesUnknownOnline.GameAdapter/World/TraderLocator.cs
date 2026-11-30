using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Both peers generate each trader at a shared spawn position. Keep that
/// identity when the native trader changes its current position.
/// </summary>
internal static class TraderLocator
{
	private static readonly ConditionalWeakTable<TraderScript, NetVector2Msg> Origins = new();

	internal static NetVector2Msg OriginOf(TraderScript trader) =>
		Origins.GetValue(trader, static current => ToPosition(current.transform.position));

	internal static NetVector2Msg ToPosition(Vector2 position) => new(position.x, position.y);

	internal static (float X, float Y) Key(NetVector2Msg position) => (position.X, position.Y);

	/// <summary>The roster must retain a generated trader when its transform has moved.</summary>
	internal static NetVector2 RosterMatchPosition(BuildingEntity entity)
	{
		if (entity.TryGetComponent<TraderScript>(out var trader))
		{
			return OriginOf(trader).ToNetVector2();
		}

		var current = entity.transform.position;
		return new NetVector2(current.x, current.y);
	}

	/// <summary>A roster copy can be created at the trader's current position.</summary>
	internal static void AdoptRosterOrigin(BuildingEntity entity, NetVector2 position)
	{
		if (entity.TryGetComponent<TraderScript>(out var trader))
		{
			Origins.Remove(trader);
			Origins.Add(trader, new NetVector2Msg(position.X, position.Y));
		}
	}

	/// <summary>The matching tolerance of <see cref="FindAt"/> (a trader's transform is the position key).</summary>
	internal const float PositionTolerance = 2f;

	/// <summary>The trader standing at the wire position, or null when this scene has none there.</summary>
	internal static TraderScript? FindAt(NetVector2Msg position, NetVector2Msg? origin = null)
	{
		var target = new Vector2(position.X, position.Y);
		foreach (var trader in Object.FindObjectsOfType<TraderScript>()) // Unity object registry
		{
			if (origin is null
				? Vector2.Distance(trader.transform.position, target) < PositionTolerance
				: Key(OriginOf(trader)) == Key(origin))
			{
				return trader;
			}
		}

		return null;
	}
}
