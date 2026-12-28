using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.PinyinSearch.Core;

/// <summary>
/// The CUO half of the mod. With CUO installed the same matcher the crafting box
/// uses also completes the console's resource-location argument, registered
/// through the framework's published stage seam
/// (<c>IModContext.ResourceCompletion</c>) instead of teaching the catalog about
/// pinyin. With CUO uninstalled this type is never touched: it is the only place
/// besides <see cref="PinyinSearchStage"/> that resolves an Abstractions type,
/// and no crafting path reaches it.
///
/// The declared native binding names the game code the mod patches — the Tier 2
/// declaration of the tiers section of <c>docs/en/reference/modification-policy.md</c>, which
/// buys visibility, never stability. The same sentence lives in the mod's
/// documentation; a host's discovery log is where the claim is checked
/// (<c>[Mods] discovered … binds …</c>).
/// </summary>
[CuoMod("cuo.pinyinsearch", "Pinyin Search", "0.1.0", NetworkMode = NetworkMode.ClientOnly,
	Icon = "cuo.pinyinsearch.png", Url = "https://github.com/XeronOwO/Casualties-Unknown-Online/tree/master/src/CasualtiesUnknownOnline.PinyinSearch.Core",
	NativeBinding = "PlayerCamera.RefreshRecipeList",
	Description = "Pinyin matching for the game's crafting search box, and for the console's "
		+ "resource-id completion when CUO is installed.")]
public sealed class PinyinSearchMod : ICuoMod
{
	private IModContext? _context;

	/// <summary>
	/// Registers the completion stage. A refusal is logged by the framework and
	/// reported here as well: the crafting half is unaffected either way, so a
	/// silent refusal would look like "pinyin completion works" until the player
	/// types.
	/// </summary>
	public void Bind(IModContext context)
	{
		PinyinSearchConfig.Activate?.Invoke();
		_context = context;
		if (PinyinSearchConfig.Entry is { } entry)
		{
			Attach(entry);
		}
		else
		{
			PinyinSearchConfig.Bound += Attach;
		}
		if (context.ResourceCompletion.TryRegisterMatchStage("pinyin", new PinyinSearchStage()))
		{
			context.Logger.LogInformation(
				"[Pinyin] console completion stage registered (enabled: {Enabled}).", PinyinSearchConfig.IsEnabled);
			return;
		}

		context.Logger.LogWarning(
			"[Pinyin] the console completion stage was refused; the crafting search box is unaffected.");
	}

	private void Attach(ConfigEntry<bool> entry)
	{
		PinyinSearchConfig.Bound -= Attach;
		if (_context is not { } context || context.Configuration is not IModConfigurationFile<ConfigFile> files)
		{
			return;
		}

		files.UseFile(entry.ConfigFile);
		var text = context.Localisation;
		text.RegisterCatalog("en", """{"cuo.pinyinsearch.label":"Search by pinyin","cuo.pinyinsearch.help":"Match Chinese names by pinyin or initials in crafting searches and console suggestions."}""");
		text.RegisterCatalog("zh", """{"cuo.pinyinsearch.catalog.name":"拼音搜索","cuo.pinyinsearch.catalog.description":"在合成搜索和控制台补全中，用拼音或首字母查找中文名称。","cuo.pinyinsearch.label":"拼音搜索","cuo.pinyinsearch.help":"在合成搜索和控制台补全中，可用拼音或首字母查找中文名称。"}""");
		context.Configuration.Toggle(entry.Definition.Key, (bool)entry.DefaultValue,
			Label, Help);
	}

	private string Label() => _context!.Localisation.Format("cuo.pinyinsearch.label");
	private string Help() => _context!.Localisation.Format("cuo.pinyinsearch.help");

	public void Initialize() => _context?.Logger.LogInformation("[Pinyin] initialized.");

	public void Start()
	{
	}

	public void Update()
	{
	}

	public void Stop()
	{
	}

	public void Dispose()
	{
		PinyinSearchConfig.Bound -= Attach;
		_context = null;
	}
}
