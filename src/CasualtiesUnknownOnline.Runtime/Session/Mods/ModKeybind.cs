using System;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>One local binding. Only a new key edge can start an action after an interruption.</summary>
internal sealed class ModKeybind(string id, ConfigEntry<string> entry, Func<string> label) : IModKeybind
{
	private bool _waitForRelease;
	internal string Id => id;
	internal string Default => (string)entry.DefaultValue;
	internal string Label => label();
	public string KeyName => entry.Value;
	public bool Pressed { get; private set; }
	public bool Held { get; private set; }
	internal bool Released { get; private set; }

	internal void Rebind(string name)
	{
		Clear();
		entry.Value = name;
	}

	internal void Clear() => Pressed = Held = Released = false;

	internal void Sample(bool available, bool down, bool held)
	{
		if (!available || _waitForRelease)
		{
			// Text entry and focus changes can hide the first reader of the edge.
			// Do not pass a deferred press to a mod when control returns to the game.
			_waitForRelease = held;
			Clear();
			return;
		}
		Released = Held && !held;
		Pressed = down && held && !Held;
		Held = held && (Pressed || Held);
	}
}
