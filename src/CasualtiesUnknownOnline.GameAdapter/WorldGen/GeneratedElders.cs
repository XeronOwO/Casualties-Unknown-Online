using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>The native elder can move and dig during the generation fade, before roster capture.</summary>
internal static class GeneratedElders
{
	private static readonly ConditionalWeakTable<BuildingEntity, NetVector2Msg> Origins = [];
	private static readonly List<(BuildingEntity Entity, Rigidbody2D Body, bool Simulated)> Held = [];

	internal static void Placed(Object instance)
	{
		if (!WorldGenRandomIsolation.IsActive || instance is not GameObject root || !root.TryGetComponent<BuildingEntity>(out var entity))
		{
			return;
		}

		var position = root.transform.position;
		Origins.Add(entity, new NetVector2Msg(position.x, position.y));
		if (PatchBridge.Impl is { IsSessionActive: true } && root.TryGetComponent<Rigidbody2D>(out var body) && body.bodyType == RigidbodyType2D.Dynamic)
		{
			// Native SpiderHandler skips both movement and target selection for static bodies.
			// A static collider can still receive OnCollisionStay2D from a moving neighbour.
			Held.Add((entity, body, body.simulated));
			body.simulated = false;
			body.bodyType = RigidbodyType2D.Static;
		}
	}

	internal static NetVector2Msg? OriginOf(BuildingEntity entity) => Origins.TryGetValue(entity, out var origin) ? origin : null;

	internal static void Release(bool guest)
	{
		foreach (var (entity, body, simulated) in Held)
		{
			if (body == null || entity == null)
			{
				continue;
			}

			if (guest)
			{
				EnemyRosterBinder.Freeze(entity);
			}
			else
			{
				body.bodyType = RigidbodyType2D.Dynamic;
			}
			body.simulated = simulated;
		}
		Held.Clear();
	}
}
