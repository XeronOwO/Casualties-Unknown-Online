using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline;

internal sealed class ModSettingsPage(ModService mods, ConfigFile file) : IModSettingsPage
{
	private readonly Dictionary<string, Action<OnlineUiIntent>> _actions = new(StringComparer.Ordinal);
	private readonly ConfigEntry<string> _trusted = file.Bind("UI", "TrustedModSites", "",
		"Hosts and ports allowed to open in a browser without another prompt. Set this to empty to forget all grants.");

	internal OnlineUiContext Context { private get; set; } = null!;

	public string T(string key) => Context.T(key);
	public bool IsTrusted(ModWebsite website) => website.IsTrusted(_trusted.Value);
	public void Trust(ModWebsite website) => _trusted.Value = website.AddTrust(_trusted.Value);

	public IReadOnlyList<ModListing> List()
	{
		var result = new List<ModListing>
		{
			new("CasualtiesUnknownOnline", "Casualties Unknown Online", T("mods.framework"),
				typeof(ModSettingsPage).Assembly, "cuo.png",
				ModWebsite.Parse("https://github.com/XeronOwO/Casualties-Unknown-Online"), true, IsFramework: true),
		};
		foreach (var mod in mods.Catalog.OrderBy(m => m.Manifest.DisplayName, StringComparer.OrdinalIgnoreCase))
		{
			var info = mod.Manifest;
			var name = Localized(info.Id + ".catalog.name", info.DisplayName);
			var description = Localized(info.Id + ".catalog.description", info.Description ?? "");
			result.Add(new ModListing(info.Id, name, description,
				mod.Instance.GetType().Assembly, info.Icon, ModWebsite.Parse(info.Url),
				Context.ModConfiguration.Mods.Any(m => m.Id == info.Id && m.Has(ModSettingScope.Local)))
			{
				DeclaredName = info.DisplayName,
			});
		}
		return result;
	}

	private string Localized(string key, string fallback)
	{
		var value = T(key);
		return value == key || string.IsNullOrWhiteSpace(value) ? fallback : value;
	}

	public IReadOnlyList<OnlineUiRowModel> Build(ModListing mod)
	{
		_actions.Clear();
		var builder = new OnlineUiPageBuilder(Context, _actions);
		if (mod.IsFramework)
		{
			OnlineUiPreferencesDrawer.Build(Context, builder);
		}
		else
		{
			builder.ModSettings(ModSettingScope.Local, mod.Id);
		}
		return builder.Rows;
	}

	public void Apply(OnlineUiIntent intent)
	{
		if (_actions.TryGetValue(intent.ControlId, out var action))
		{
			action(intent);
		}
	}
}
