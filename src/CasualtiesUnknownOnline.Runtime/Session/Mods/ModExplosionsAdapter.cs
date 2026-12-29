using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

internal sealed class ModExplosionsAdapter(ModManifest manifest, SessionService session, IModExplosions effects, ILogger log)
	: IModExplosions
{
	public bool TryDetonate(ModExplosion blast) => Allowed(SessionRole.Host, blast) && effects.TryDetonate(blast);

	public bool TryReplay(ModExplosion blast) => Allowed(SessionRole.Guest, blast) && effects.TryReplay(blast);

	private bool Allowed(SessionRole role, ModExplosion blast) =>
		ModPermissionGate.Try(log, manifest, ModPermission.AuthorEffects)
		&& ModPermissionGate.Try(log, manifest, ModPermission.SpawnEntity)
		&& manifest.NetworkMode is NetworkMode.Synchronized or NetworkMode.Authoritative or NetworkMode.RequiresAllPlayers
		&& session.SessionActive && session.LocalInWorld && session.Role == role
		&& blast != null && float.IsFinite(blast.X) && float.IsFinite(blast.Y)
		&& blast.Radius is > 0f and <= 100f && blast.Velocity is >= 0f and <= 1000f
		&& Damage(blast.StructuralDamage) && Damage(blast.MaxMuscleDamage) && Damage(blast.MaxSkinDamage)
		&& Damage(blast.MinBleeding) && Damage(blast.MaxBleeding) && blast.MinBleeding <= blast.MaxBleeding
		&& Chance(blast.SkinDamageChance) && Chance(blast.BoneBreakChance) && Chance(blast.DislocationChance)
		&& Chance(blast.DisfigureChance) && Chance(blast.DismemberChance) && Chance(blast.BleedChance)
		&& Chance(blast.ShrapnelChance);

	private static bool Damage(float amount) => amount is >= 0f and <= 100000f;
	private static bool Chance(float value) => value is >= 0f and <= 1f;
}
