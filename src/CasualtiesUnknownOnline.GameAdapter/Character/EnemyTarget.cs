using CasualtiesUnknownOnline.GameState.Domains.Entities;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// One in-world player the host-side enemy AI may target: the authoritative
/// stream position plus the local render body when a clone exists for limb
/// resolution. Split out of <see cref="EnemyCombatDirector"/> as the target
/// resolver's data carrier.
/// </summary>
internal readonly struct EnemyTarget(ulong steamId, Vector2 position, Body? body, Vector2 velocity, bool conscious)
{
	internal ulong SteamId { get; } = steamId;

	internal Vector2 Position { get; } = position;

	internal Body? Body { get; } = body;
	internal Vector2 Velocity { get; } = velocity;
	internal bool Conscious { get; } = conscious;

	internal EnemyTargetFact ToFact(bool local) => new(SteamId, (Position.x, Position.y), local, Body != null);
}
