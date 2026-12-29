namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>World-space blast parameters with the game's default damage profile.
/// Damage ranges start at zero. All chances are probabilities between zero and one.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public sealed class ModExplosion
{
	public float X { get; set; }
	public float Y { get; set; }
	public float Radius { get; set; } = 12f;
	public float Velocity { get; set; } = 60f;
	public float StructuralDamage { get; set; } = 500f;
	public float MaxMuscleDamage { get; set; } = 60f;
	public float MaxSkinDamage { get; set; } = 75f;
	public float SkinDamageChance { get; set; } = 0.2f;
	public float BoneBreakChance { get; set; } = 0.06f;
	public float DislocationChance { get; set; } = 0.135f;
	public float DisfigureChance { get; set; } = 0.34f;
	public float DismemberChance { get; set; }
	public float BleedChance { get; set; } = 0.15f;
	public float MinBleeding { get; set; } = 4f;
	public float MaxBleeding { get; set; } = 30f;
	public float ShrapnelChance { get; set; } = 0.4f;
}
