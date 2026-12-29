using System;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Native enemy damage supplies force. Crafting quality never multiplies it.</summary>
public readonly record struct PlayerInjury(float Skin, float Muscle, float Bleed, float Pain, float Internal, float Fracture, float Wear)
{
	public static PlayerInjury From(StrikeKind kind, float power, float armour)
	{
		// Diminishing returns above a heavy hand tool. Guns have their own
		// scale because their damage is already divided among pellets.
		var force = kind == StrikeKind.Bullet ? Math.Min(155f, power * 0.62f)
			: Math.Min(120f, Math.Min(60f, power) + Math.Max(0, power - 60f) * 0.25f);
		var wound = force / Math.Max(0.1f, armour);
		var (skin, muscle, bleed, pain, vital, bone) = kind switch
		{
			StrikeKind.Fist => (0.08f, 0.24f, 0f, 0.45f, 0.03f, 0.04f),
			StrikeKind.Claw => (0.42f, 0.18f, 0.1f, 0.36f, 0.03f, 0.02f),
			StrikeKind.Blunt => (0.12f, 0.35f, 0.01f, 0.58f, 0.08f, 0.22f),
			StrikeKind.Hammer => (0.16f, 0.62f, 0.02f, 0.85f, 0.21f, 0.85f),
			StrikeKind.Blade => (0.65f, 0.39f, 0.23f, 0.55f, 0.08f, 0.08f),
			StrikeKind.Tool => (0.34f, 0.25f, 0.10f, 0.32f, 0.04f, 0.08f),
			StrikeKind.Bullet => (0.60f, 0.56f, 0.24f, 0.67f, 0.14f, 0.32f),
			_ => throw new ArgumentOutOfRangeException(nameof(kind)),
		};
		return new PlayerInjury(skin * wound, muscle * wound, bleed * wound, pain * wound,
			vital * wound, Math.Min(1f, bone * wound / 100f), force * 0.002f);
	}
}
