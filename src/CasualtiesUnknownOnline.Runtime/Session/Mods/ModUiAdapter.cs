using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>
/// The per-mod UI registry: windows and native sections share one id space. Register
/// failures are logged and refused (empty id/title, null draw handler,
/// duplicate id); the mod id is scoped by construction because the adapter
/// belongs to exactly one mod context.
/// </summary>
internal sealed class ModUiAdapter(ModManifest manifest, ILogger log) : IModUi
{
	private readonly List<ModUiWindow> _windows = [];
	private readonly List<ModUiSection> _layouts = [];
	private int _nextSection;

	public bool Register(string id, string title, Action<IModUiWindow> draw)
	{
		if (!CanRegister(id, title, draw))
		{
			return false;
		}

		_windows.Add(new ModUiWindow(manifest.Id, id, title, draw));
		return true;
	}

	public bool RegisterLayout(string id, string title, Action<IModUiLayout> draw)
	{
		if (!CanRegister(id, title, draw))
		{
			return false;
		}

		_layouts.Add(new ModUiSection(manifest.Id, id, title, ++_nextSection, draw, log));
		return true;
	}

	public bool RegisterOnlineTab(string id, string titleKey, Action<IModUiLayout> draw)
	{
		if (!CanRegister(id, titleKey, draw) || !titleKey.StartsWith(manifest.Id + ".", StringComparison.Ordinal))
		{
			return false;
		}

		_layouts.Add(new ModUiSection(manifest.Id, id, titleKey, ++_nextSection, draw, log) { IsTab = true });
		return true;
	}

	public bool ToggleOnlineTab(string id)
	{
		var tab = _layouts.Find(section => section.IsTab && section.Id == id);
		if (tab == null)
		{
			return false;
		}

		tab.RequestToggle();
		return true;
	}

	private bool CanRegister(string id, string title, Delegate draw)
	{
		if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(title) || draw is null)
		{
			log.LogWarning("[Mods] {ModId} tried to register an invalid mod UI window (empty id/title or null draw) — refused.",
				manifest.Id);
			return false;
		}

		if (IsRegistered(id))
		{
			log.LogWarning("[Mods] {ModId}/{Id} is already registered as a UI window — the duplicate is refused.",
				manifest.Id, id);
			return false;
		}

		return true;
	}

	public bool Unregister(string id)
	{
		var index = _windows.FindIndex(w => w.Id == id);
		if (index >= 0)
		{
			_windows.RemoveAt(index);
			return true;
		}

		index = _layouts.FindIndex(section => section.Id == id);
		if (index < 0)
		{
			return false;
		}

		_layouts[index].Unregister();
		_layouts.RemoveAt(index);
		return true;
	}

	public bool IsRegistered(string id) => _windows.Any(w => w.Id == id) || _layouts.Any(section => section.Id == id);

	public IReadOnlyCollection<string> WindowIds => [.. _windows.Select(w => w.Id), .. _layouts.Select(section => section.Id)];

	internal IReadOnlyList<ModUiWindow> Windows => _windows;

	internal IReadOnlyList<ModUiSection> Layouts => _layouts;
}
