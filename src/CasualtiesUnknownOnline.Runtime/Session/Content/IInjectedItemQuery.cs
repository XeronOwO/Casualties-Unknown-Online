using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.Runtime.Session.Content;

/// <summary>Which mod definitions actually occupy their native item-table keys, not merely registered them.</summary>
public interface IInjectedItemQuery
{
	bool IsInjected(string bareId);
	bool IsInjected(ModContentRegistration registration);
}
