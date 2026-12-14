using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>A loaded mod keeps the same context across sessions.</summary>
internal sealed record LoadedMod(ModManifest Manifest, ICuoMod Instance, ModContext Context);
