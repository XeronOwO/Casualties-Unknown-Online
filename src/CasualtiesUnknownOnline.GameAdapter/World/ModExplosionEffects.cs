using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal sealed class ModExplosionEffects(ISessionControl session, TrapVisualReplay replay) : IModExplosions
{
	bool IModExplosions.TryDetonate(ModExplosion blast)
	{
		if (session.Role != SessionRole.Host || !BlastReady())
		{
			return false;
		}
		WorldGeneration.CreateExplosion(BlastParameters(blast));
		return true;
	}

	bool IModExplosions.TryReplay(ModExplosion blast)
	{
		if (session.Role != SessionRole.Guest || !BlastReady())
		{
			return false;
		}
		using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
		replay.ReplayExplosion(BlastParameters(blast));
		return true;
	}

	private static bool BlastReady() => WorldGeneration.world != null && WorldGeneration.world.worldExists
		&& !WorldGeneration.world.generatingWorld && PlayerCamera.main != null && PlayerCamera.main.body != null;

	private static ExplosionParams BlastParameters(ModExplosion blast) => new()
	{
		position = new Vector2(blast.X, blast.Y),
		range = blast.Radius,
		velocity = blast.Velocity,
		structuralDamage = blast.StructuralDamage,
		muscleDamage = new RangeF(0f, blast.MaxMuscleDamage),
		skinDamage = new RangeF(0f, blast.MaxSkinDamage),
		skinDamageChance = blast.SkinDamageChance,
		boneBreakChance = blast.BoneBreakChance,
		dislocationChance = blast.DislocationChance,
		disfigureChance = blast.DisfigureChance,
		dismemberChance = blast.DismemberChance,
		bleedChance = blast.BleedChance,
		bleedAmount = new RangeF(blast.MinBleeding, blast.MaxBleeding),
		shrapnelChance = blast.ShrapnelChance
	};
}
