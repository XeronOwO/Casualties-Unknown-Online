namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Optional appearance for stains left by bleeding players. Ground stains use
/// the liquid's RGB tint. Each peer loads wall art from the declaring mod.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModBloodAppearance
{
	/// <summary>A PNG reference created with <see cref="ModSprite.Embedded"/>.</summary>
	string WallSprite { get; }

	/// <summary>Read on the bleeding player's client when a new stain appears.</summary>
	bool AppliesToLocalPlayer { get; }
}
