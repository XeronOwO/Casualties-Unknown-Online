using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>One rule per category. Store stable names, never indices in the recipe table.</summary>
internal sealed class RecipeRules
{
	private readonly CasualtiesCraftMod _mod;
	private readonly string _category;
	private readonly RecipeSpec[] _rows;
	private readonly Dictionary<string, RecipeSpec> _names;
	private readonly IModSetting<string> _setting;
	private bool _expanded;
	private string? _encoded;
	private HashSet<RecipeSpec> _enabled = [];

	internal RecipeRules(CasualtiesCraftMod mod, string category, RecipeSpec[] rows)
	{
		_mod = mod;
		_category = category;
		_rows = rows;
		_names = rows.ToDictionary(row => row.ShortName, StringComparer.Ordinal);
		var initial = Encode(new HashSet<RecipeSpec>(rows.Where(row => !row.Disabled)));
		_setting = mod.Context.Configuration.Custom("Recipes." + category, initial,
			value => TryRead(value, out _), Draw, () => mod.Label(category),
			() => mod.Label("help"), ModSettingScope.Rule, Describe);
	}

	internal bool Allows(RecipeSpec row)
	{
		var current = _setting.Value;
		if (_encoded != current)
		{
			TryRead(current, out _enabled);
			_encoded = current;
		}
		return _enabled.Contains(row);
	}

	// Only suffixes from this mod's own recipe category can resolve. Listing the
	// shorter set keeps every combination below the rule packet's 512-character limit.
	private string Encode(HashSet<RecipeSpec> enabled)
	{
		var allow = "+" + string.Join(",", _names.Where(pair => enabled.Contains(pair.Value)).Select(pair => pair.Key));
		var deny = "-" + string.Join(",", _names.Where(pair => !enabled.Contains(pair.Value)).Select(pair => pair.Key));
		return allow.Length < deny.Length ? allow : deny;
	}

	private bool TryRead(string value, out HashSet<RecipeSpec> enabled)
	{
		enabled = [];
		if (value.Length == 0 || value[0] is not ('+' or '-'))
		{
			return false;
		}

		if (value.Length > 1)
		{
			foreach (var key in value.Substring(1).Split(','))
			{
				if (!_names.TryGetValue(key, out var recipe) || !enabled.Add(recipe))
				{
					return false;
				}
			}
		}
		if (value[0] == '-')
		{
			enabled.SymmetricExceptWith(_rows);
		}
		return true;
	}

	private void Draw(IModUiLayout ui, IModSetting<string> setting)
	{
		var count = _rows.Count(Allows);
		ui.Button("expand." + _category, (_expanded ? "− " : "+ ") + _mod.Label("allowed", count, _rows.Length),
			() => _expanded = !_expanded);
		if (!_expanded)
		{
			return;
		}
		foreach (var row in _rows)
		{
			ui.Toggle(row.Key, _mod.Name(row), Allows(row), on =>
			{
				if (!TryRead(setting.Value, out var next))
				{
					return;
				}
				if (on)
				{
					next.Add(row);
				}
				else
				{
					next.Remove(row);
				}
				setting.TrySet(Encode(next));
			});
		}
	}

	private string Describe(string value)
	{
		TryRead(value, out var enabled);
		var disabled = _rows.Where(row => !enabled.Contains(row)).ToArray();
		return disabled.Length == 0
			? _mod.Label("allowed", enabled.Count, _rows.Length)
			: _mod.Label("disabled", string.Join(", ", disabled.Select(_mod.Name)));
	}
}
