using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>Preset values are menu defaults only. Gameplay reads the resolved, replicated run.</summary>
internal static class RunChallenges
{
	internal const string HideCannonCue = "cuohidecannoncue";
	internal const string ConcealedTraps = "cuoconcealedtraps";
	internal const string MoreFogLayers = "cuomorefoglayers";
	internal const string NoLastStandGuarantee = "cuonolaststandguarantee";
	internal static AmputationRules Amputation => new(Enabled(AmputationRules.Key));
	internal const string WeakAntivenom = "cuoweakantivenom";
	internal const string CactusKnockdown = "cuocactusknockdown";
	private const string Divider = "cuochallenges";

	private static readonly RunSettingBool[] Rows =
	[
		new(HideCannonCue) { divider = Divider }, new(ConcealedTraps), new(MoreFogLayers),
		new(NoLastStandGuarantee), new(AmputationRules.Key), new(WeakAntivenom), new(CactusKnockdown),
	];
	private static LiquidType.OnHealthUse? _inject;
	private static ILocalizationService? _language;
	private static (string Original, string Notice, string Text)? _lastDescription;

	internal static bool Enabled(string name) => WorldGeneration.runSettings?.ContainsKey(name) == true
		&& WorldGeneration.GetRunSettingBool(name);

	internal static void Register(ILocalizationService language)
	{
		_language = language;
		var antivenom = Liquids.Registry["antivenom"];
		_inject ??= antivenom.onHealthUse;
		antivenom.onHealthUse = InjectAntivenom;
		foreach (var row in Rows)
		{
			if (!RunSettings.settingTypes.Contains(row))
			{
				RunSettings.settingTypes.Add(row);
			}
			foreach (var preset in RunSettings.presets)
			{
				preset.presetValues[row.name] = preset.presetName == "desolate";
			}
		}
	}

	internal static void Unregister()
	{
		_language = null;
		_lastDescription = null;
		if (_inject is not null && Liquids.Registry["antivenom"].onHealthUse == InjectAntivenom)
		{
			Liquids.Registry["antivenom"].onHealthUse = _inject;
			_inject = null;
		}

		foreach (var row in Rows)
		{
			if (RunSettings.settingTypes.Remove(row))
			{
				foreach (var preset in RunSettings.presets)
				{
					preset.presetValues.Remove(row.name);
				}
			}
		}
	}

	// The native tooltip is resolved once, but the CUO language can change
	// with the menu open. A sustained hover calls this every rendered frame.
	internal static string Description(string key, string original)
	{
		if (key != "presetdesolatedsc" || _language is null)
		{
			return original;
		}

		var notice = _language.T("challenge.desolate");
		if (_lastDescription is { } last && last.Original == original && last.Notice == notice)
		{
			return last.Text;
		}

		var text = original + "\n<color=#FF5050>" + notice + "</color>";
		_lastDescription = (original, notice, text);
		return text;
	}

	private static void InjectAntivenom(float ml, Limb limb)
	{
		if (Enabled(WeakAntivenom))
		{
			limb.body.venomTotal -= ml * 0.02f * 40f;
			return;
		}
		_inject!(ml, limb);
	}

	// Match the surrounding native menu, even if the Online window uses a different language.
	internal static void Localize()
	{
		if (Locale.currentLang is null)
		{
			Locale.LoadLanguage();
		}

		// A community pack's file name need not be a language code.
		var chinese = Locale.currentLangName?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true
			|| Locale.currentLang?.name?.Contains("中文") == true;
		var table = chinese ? LocalizationCatalog.Chinese : LocalizationCatalog.English;
		if (Locale.currentLang?.other is { } labels)
		{
			FillLabels(labels, key => table[key]);
		}
	}

	internal static void FillLabels(Dictionary<string, string> labels, Func<string, string> lookup)
	{
		labels["rundiv" + Divider] = lookup("challenge.title");
		Add(HideCannonCue, lookup("challenge.cannon"), lookup("challenge.cannon.tip"));
		Add(ConcealedTraps, lookup("challenge.traps"), lookup("challenge.traps.tip"));
		Add(MoreFogLayers, lookup("challenge.fog"), lookup("challenge.fog.tip"));
		Add(NoLastStandGuarantee, lookup("challenge.stand"), lookup("challenge.stand.tip"));
		Add(AmputationRules.Key, lookup("challenge.amputation"), lookup("challenge.amputation.tip"));
		Add(WeakAntivenom, lookup("challenge.antivenom"), lookup("challenge.antivenom.tip"));
		Add(CactusKnockdown, lookup("challenge.cactus"), lookup("challenge.cactus.tip"));

		void Add(string name, string title, string description)
		{
			labels["runset" + name] = title;
			labels["runset" + name + "dsc"] = description;
		}
	}
}
