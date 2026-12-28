using System;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.PinyinSearch.Core;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Mods;
using CasualtiesUnknownOnline.Tests.Patching;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.PinyinSearch;

/// <summary>
/// The mod's console half on the PRODUCTION path (ticket acceptance): the real
/// <c>[CuoMod]</c> entry point binds to a loaded mod's
/// <see cref="IModContext"/>, registers its stage through the framework's
/// completion seam, and the console's resource-location completion then answers
/// pinyin input with the canonical id. The stage-level rows live in
/// <see cref="PinyinSearchStageTests"/>; this test exists because "the mod
/// widens the console" is a claim only the production composition can prove.
/// </summary>
[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public class PinyinSearchModConsoleTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	private static readonly ResourceLocationEntry Fentanyl =
		new(ContentId.Parse("casualties_unknown:fentanyl"), ModContentKind.Item, "芬太尼");

	[Theory]
	[InlineData("fent")]
	[InlineData("ftn")]
	[InlineData("芬太")]
	[InlineData("casualties_unknown:fent")]
	public void Suggest_ReachesTheCanonicalId_FromPinyinInitialsChineseAndIdPrefixes(string query)
	{
		var host = Host(out var context);
		var suggestions = host.Services.GetRequiredService<ICommandArgumentSuggestions>();

		Assert.True(context.ResourceCompletion.IsMatchStageRegistered("pinyin"));

		var suggestion = Assert.Single(suggestions.Suggest(CommandArgumentKind.ResourceLocation, query));

		Assert.Equal("casualties_unknown:fentanyl", suggestion.Text);
	}

	[Fact]
	public void AConfigurationEditReachesTheStandalonePluginAndConsoleTogether()
	{
		using var host = Host(out var context, enabled: false);
		var view = Assert.Single(((ModConfigurationAdapter)context.Configuration).Render(ModSettingScope.Local));
		var action = Assert.Single(view.Actions);
		action.Value(new OnlineUiIntent(OnlineUiIntentKind.ControlToggled, action.Key, Flag: true));
		Assert.True(PinyinSearchConfig.IsEnabled);
		Assert.Single(host.Services.GetRequiredService<ICommandArgumentSuggestions>()
			.Suggest(CommandArgumentKind.ResourceLocation, "ftn"));
		var entry = PinyinSearchConfig.Entry!;
		var file = new ConfigFile(entry.ConfigFile.ConfigFilePath, false);
		Assert.True(file.Bind("General", "Enabled", false).Value);
	}

	[Fact]
	public void StandaloneUsesTheExactFileProvidedByBepInEx()
	{
		var path = Path.Combine(TestScratch.Root, $"search-{Guid.NewGuid():N}.cfg");
		var file = new ConfigFile(path, false);
		var original = file.Bind("General", "Enabled", true);
		var bound = PinyinSearchConfig.Bind(file, false);
		Assert.Same(original, bound);
		Assert.Same(file, bound.ConfigFile);
		Assert.True(bound.Value);
		bound.Value = false;
		Assert.False(new ConfigFile(path, false).Bind("General", "Enabled", true).Value);
	}

	[Fact]
	public void Suggest_SwitchOff_KeepsTheNativeRanks()
	{
		var host = Host(out _, enabled: false);
		var suggestions = host.Services.GetRequiredService<ICommandArgumentSuggestions>();

		Assert.Empty(suggestions.Suggest(CommandArgumentKind.ResourceLocation, "ftn"));
		Assert.Equal(
			["casualties_unknown:fentanyl"],
			suggestions.Suggest(CommandArgumentKind.ResourceLocation, "casualties_unknown:fent").Select(s => s.Text));
	}

	/// <summary>
	/// A host whose composition carries the fentanyl entry, with the mod's real
	/// entry point bound to a loaded mod's context (the same context path
	/// <c>ModResourceCompletionConsoleTests</c> uses).
	/// </summary>
	private static TestNode Host(out IModContext context, bool enabled = true)
	{
		Switch(enabled);
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services =>
			services.AddSingleton<IResourceLocationSource>(new StubResourceSource(Fentanyl)));

		context = ContextOf(host);
		new PinyinSearchMod().Bind(context);
		return host;
	}

	/// <summary>Binds the mod's switch to a throwaway config file; the surfaces read it live.</summary>
	private static void Switch(bool enabled)
	{
		var path = Path.Combine(TestScratch.Root, "cuo-tests", $"pinyin-{Guid.NewGuid():N}.cfg");
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		PinyinSearchConfig.Bind(new ConfigFile(path, saveOnInit: true), enabled);
	}

	private static IModContext ContextOf(TestNode node) =>
		((TestDataMod)node.Services.GetRequiredService<ModService>().LoadedMods.Single(m => m is TestDataMod)).Context!;
}
