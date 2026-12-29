namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>Optional alternative to cloning a native building. A nonempty sprite
/// creates a fixed object with a centered box matching the image in world units.</summary>
public interface IModBuildingVisual
{
	/// <summary>Use <see cref="ModSprite.Embedded"/> and leave <see cref="IModBuildingDefinition.TemplateId"/> empty.</summary>
	string SpritePath { get; }

	/// <summary>Solid buildings block movement. Other buildings remain selectable on the interaction layer.</summary>
	bool Solid { get; }
}
