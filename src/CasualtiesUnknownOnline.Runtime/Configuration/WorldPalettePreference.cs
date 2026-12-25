using BepInEx.Configuration;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>The saved client choice and the renderer's ability to apply it are independent.</summary>
internal sealed class WorldPalettePreference(ConfigEntry<WorldPalette> entry)
{
	internal WorldPalette Current
	{
		get => entry.Value is WorldPalette.Violet or WorldPalette.Teal ? entry.Value : WorldPalette.Original;
		set => entry.Value = value;
	}

	internal bool Unavailable { get; set; }
}
