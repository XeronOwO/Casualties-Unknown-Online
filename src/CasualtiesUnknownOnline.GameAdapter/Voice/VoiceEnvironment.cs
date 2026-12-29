using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Voice;

internal sealed class VoiceEnvironment(ISessionControl session, IPlayerAnchorQuery anchors)
{
	private static readonly Vector2[] Directions =
	[
		Vector2.left, Vector2.up, Vector2.right, Vector2.down,
		new(-0.7071f, 0.7071f), new(0.7071f, 0.7071f), new(0.7071f, -0.7071f), new(-0.7071f, -0.7071f),
	];

	private readonly int _ground = LayerMask.GetMask("Ground");

	internal VoiceAcoustics Sample(ulong speaker)
	{
		if (!session.LocalInWorld || !session.IsRemoteInWorld(speaker) || WorldGeneration.world == null
			|| PlayerCamera.main == null || PlayerCamera.main.body == null
			|| PlayerCamera.main.body.limbs is not { Length: > 0 } limbs || limbs[0] == null
			|| !anchors.TryGetRemoteHeadPosition(speaker, out var x, out var y))
		{
			return VoiceAcoustics.Lobby;
		}

		var from = new Vector2(x, y);
		Vector2 to = limbs[0].transform.position;
		var delta = from - to;
		var offset = Vector2.Perpendicular(delta.normalized) * 0.4f;
		var cover = Obstruction(from, to) * 0.5f
			+ Obstruction(from + offset, to + offset) * 0.25f
			+ Obstruction(from - offset, to - offset) * 0.25f;
		var openness = (Openness(from) + Openness(to)) * 0.5f;
		return VoiceAcoustics.Cave(delta.x, delta.y, cover, openness, Submerged(from), Submerged(to));
	}

	private float Obstruction(Vector2 a, Vector2 b) => Physics2D.Linecast(a, b, _ground) ? 1 : 0;

	private float Openness(Vector2 head)
	{
		const float range = 14f;
		var total = 0f;
		foreach (var dir in Directions)
		{
			var hit = Physics2D.Raycast(head, dir, range, _ground);
			total += hit ? hit.distance : range;
		}
		return total / (Directions.Length * range);
	}

	private static bool Submerged(Vector2 head) =>
		FluidManager.main != null && FluidManager.main.fluid != null
		&& FluidManager.main.HasLiquid(WorldGeneration.world.WorldToBlockPos(head));
}
