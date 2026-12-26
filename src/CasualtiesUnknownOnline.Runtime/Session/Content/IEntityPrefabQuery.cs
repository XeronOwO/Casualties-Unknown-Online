using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.Runtime.Session.Content;

/// <summary>Building prefabs that can be recreated by the other peers.</summary>
public interface IEntityPrefabQuery
{
	IReadOnlyList<ResourceLocationEntry> NativeEntries { get; }
	bool IsInjected(string bareId);
	bool IsInjected(ModContentRegistration registration);
}
