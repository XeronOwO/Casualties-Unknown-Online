using System;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>Type-erased view for the rule announcement and UI. Values remain typed in the editor.</summary>
internal interface IModSettingBinding : IDisposable
{
	string ModId { get; }
	string Key { get; }
	ModSettingScope Scope { get; }
	string Serialized { get; }
	string Title { get; }
	bool TrySetSerialized(string serialized);
	string Describe(string serialized);
	Action? Stage(string serialized);
	void Reset();
	void Draw(ModUiLayoutBuilder view);
}
