namespace CasualtiesCraft;

internal readonly struct BowProfile(float damage, float force, int durability, string art)
{
	internal float Damage { get; } = damage;
	internal float Force { get; } = force;
	internal float Wear { get; } = 1f / durability;
	internal string Art { get; } = art;

	internal static BowProfile For(string id) => id switch
	{
		"makeshiftbow" => new(20f, 2f, 30, "makeshift_bow"),
		"metalbow" => new(30f, 2.5f, 100, "metal_bow"),
		"titaniumbow" => new(50f, 3f, 500, "titanium_bow"),
		_ => default
	};

	internal float Power(int slot) => slot == 0 ? Damage : 10f + (Damage - 10f) * 0.8f;
}
