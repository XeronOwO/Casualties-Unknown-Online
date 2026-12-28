extern alias GameRef;

using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.Configuration;
using Xunit;
using Setting = GameRef::Setting;
using SettingBool = GameRef::SettingBool;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecipeColorPreferenceTests
{
	[Fact]
	public void SettingsMenuHidesOnlyTheDuplicateWithoutEditingTheGameProfile()
	{
		var other = new SettingBool { name = "fullscreen" };
		var duplicate = new SettingBool { name = "clearerrecipes", value = false };
		List<Setting> profile = [duplicate, other];
		var view = profile;
		CraftingPatches.RecipeMenuPatch.Postfix(ref view);
		Assert.Same(other, Assert.Single(view));
		Assert.Equal(2, profile.Count);
		Assert.Same(duplicate, profile[0]);
		Assert.False(duplicate.value);
	}

	[Fact]
	public void ColorsPersistOnlyInTheClientsOwnConfig()
	{
		var path = Path.Combine(TestScratch.Root, $"recipes-{Guid.NewGuid():N}.cfg");
		var file = new ConfigFile(path, false);
		var preference = new RecipeColorPreference(file);
		Assert.True(preference.Current);
		preference.Current = false;
		Assert.False(new RecipeColorPreference(new ConfigFile(path, false)).Current);
		Assert.True(new RecipeColorPreference(new ConfigFile(path + ".other.cfg", false)).Current);
		Assert.Contains("RecipeColors = false", File.ReadAllText(path));
		preference.Current = true;
		Assert.True(new RecipeColorPreference(new ConfigFile(path, false)).Current);
	}
}
