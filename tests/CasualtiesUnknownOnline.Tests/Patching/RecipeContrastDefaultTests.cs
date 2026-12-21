extern alias GameRef;

using System.Collections.Generic;
using System.Reflection;
using Xunit;
using Setting = GameRef::Setting;
using SettingBool = GameRef::SettingBool;
using SettingInt = GameRef::SettingInt;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecipeContrastDefaultTests
{
	[Fact]
	public void FreshProfileUsesNativeContrastAndSavedChoiceStillWins()
	{
		var other = new SettingBool { name = "fullscreen", value = false };
		var contrast = new SettingBool { name = "clearerrecipes", value = false };
		var applied = 0;
		contrast.apply = () => applied++;
		List<Setting> settings = [other, contrast];

		SetDefaults(settings);
		Assert.True(contrast.value);
		Assert.False(other.value);
		Assert.Equal(0, applied);
		Assert.Equal(2, settings.Count);

		contrast.SetValue(false);
		contrast.Apply();
		Assert.False(contrast.value);
		Assert.Equal(1, applied);
	}

	[Fact]
	public void MissingOrChangedNativeOptionIsNotReplaced()
	{
		List<Setting> settings = [];
		SetDefaults(settings);
		Assert.Empty(settings);

		var changed = new SettingInt { name = "clearerrecipes", value = 7 };
		settings.Add(changed);
		SetDefaults(settings);
		Assert.Same(changed, Assert.Single(settings));
		Assert.Equal(7, changed.value);
	}

	private static void SetDefaults(List<Setting> settings) =>
		GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Patches.CraftingPatches+RecipeContrastDefaultPatch", true)!
			.GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [settings]);
}
