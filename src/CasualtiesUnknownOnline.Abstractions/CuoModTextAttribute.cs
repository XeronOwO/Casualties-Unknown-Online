using System;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Gives a mod a localized name and description in Settings even before it runs.
/// Add one attribute per language to the class that carries <see cref="CuoModAttribute"/>.
/// The manifest provides the fallback when the selected language has no translation.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class CuoModTextAttribute(string language, string displayName, string description) : Attribute
{
	/// <summary>The CUO language code, such as en or zh.</summary>
	public string Language { get; } = language;

	/// <summary>The name in the installed mod list.</summary>
	public string DisplayName { get; } = displayName;

	/// <summary>A short explanation of the mod's purpose.</summary>
	public string Description { get; } = description;
}
