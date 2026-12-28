using System;
using System.IO;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Localization;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Localization;

public sealed class LocalizationServiceTests
{
	[Theory]
	[InlineData("en", "cheats", "now", "auto", "joins", "whitelist")]
	[InlineData("zh", "作弊", "本局", "跨局", "加入", "白名单")]
	public void MemberControlsDistinguishImmediateCheatsFromAutomaticGrants(
		string language, string cheats, string now, string automatic, string join, string ambiguous)
	{
		var service = new LocalizationService(new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions { Language = language }));
		foreach (var key in new[] { "grant", "revoke", "whitelist", "unwhitelist", "granted_only", "granted_whitelisted", "whitelisted", "neither" })
		{
			var text = service.T("admin.cheat." + key);
			Assert.DoesNotContain(ambiguous, text, StringComparison.OrdinalIgnoreCase);
			Assert.DoesNotContain(join, text, StringComparison.OrdinalIgnoreCase);
			if (key is not ("whitelist" or "unwhitelist"))
			{
				Assert.Contains(now, text, StringComparison.OrdinalIgnoreCase);
				Assert.Contains(cheats, text, StringComparison.OrdinalIgnoreCase);
			}
			if (key is not ("grant" or "revoke"))
			{
				Assert.Contains(automatic, text, StringComparison.OrdinalIgnoreCase);
			}
		}

		Assert.Contains(join, service.T("admin.cheat.whitelist_help"), StringComparison.OrdinalIgnoreCase);
		Assert.Contains(cheats, service.T("admin.cheat.whitelist_help"), StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void ARegisteredModLanguageIsOfferedAndReadsItsOwnKeys()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions());
		var service = new LocalizationService(monitor);
		service.RegisterCatalog("de", """{"tab.home": "Startseite", "mod.example.hello": "Hallo"}""");
		monitor.Set(new LocalizationOptions { Language = "de" });

		Assert.Contains("de", service.SupportedLanguages);
		Assert.Equal("Startseite", service.T("tab.home"));
		Assert.Equal("Hallo", service.T("mod.example.hello"));
		Assert.Equal("de", service.Language);
	}

	[Fact]
	public void AModCannotRedefineABuiltInLanguageKey()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions());
		var service = new LocalizationService(monitor);
		service.RegisterCatalog("en", """{"tab.home": "Hijacked", "mod.example.hello": "Hallo"}""");

		Assert.Equal("Home", service.T("tab.home"));
		Assert.Equal("Hallo", service.T("mod.example.hello"));
	}

	[Fact]
	public void ARegisteredLanguageSwitchesWithTheLanguageSetting()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions());
		var service = new LocalizationService(monitor);
		service.RegisterCatalog("de", """{"tab.home": "Startseite"}""");
		monitor.Set(new LocalizationOptions { Language = "de" });

		Assert.Equal("de", service.Language);
		Assert.Equal("Startseite", service.T("tab.home"));
	}

	[Fact]
	public void AMalformedModCatalogueIsRefusedByName()
	{
		var service = new LocalizationService(new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions()));

		var error = Assert.Throws<InvalidDataException>(() => service.RegisterCatalog("de", """{"tab.home": }"""));
		Assert.Contains("mod catalogue 'de'", error.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void DefaultsToEnglish()
	{
		var service = new LocalizationService(new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions()));

		Assert.Equal("Home", service.T("tab.home"));
		Assert.Equal("en", service.Language);
	}

	[Fact]
	public void ChineseLanguageReturnsChineseText()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions());
		var service = new LocalizationService(monitor);
		monitor.Set(new LocalizationOptions { Language = "zh" });

		Assert.Equal("首页", service.T("tab.home"));
		Assert.Equal("zh", service.Language);
	}

	[Fact]
	public void ChineseRegionalCodeNormalizesToZh()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions());
		var service = new LocalizationService(monitor);
		monitor.Set(new LocalizationOptions { Language = "zh-CN" });

		Assert.Equal("zh", service.Language);
		Assert.Equal("首页", service.T("tab.home"));
	}

	[Fact]
	public void UnknownLanguageFallsBackToEnglish()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions());
		var service = new LocalizationService(monitor);
		monitor.Set(new LocalizationOptions { Language = "fr" });

		Assert.Equal("en", service.Language);
		Assert.Equal("Home", service.T("tab.home"));
	}

	[Fact]
	public void MissingKeyReturnsKeyItself()
	{
		var service = new LocalizationService(new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions()));

		Assert.Equal("no.such.key", service.T("no.such.key"));
	}

	[Fact]
	public void FormatUsesLocalizedFormatString()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions());
		var service = new LocalizationService(monitor);
		monitor.Set(new LocalizationOptions { Language = "zh" });

		Assert.Equal("大厅：123", service.Format("home.lobby", 123));
	}

	[Fact]
	public void LanguageChangedFiresOnConfigHotReload()
	{
		var monitor = new MutableOptionsMonitor<LocalizationOptions>(new LocalizationOptions());
		var service = new LocalizationService(monitor);
		string? changed = null;
		service.LanguageChanged += language => changed = language;

		monitor.Set(new LocalizationOptions { Language = "zh" });

		Assert.Equal("zh", changed);
	}

	[Fact]
	public void LegacyInventoryExpansionKeysAreRemoved()
	{
		Assert.False(LocalizationCatalog.English.ContainsKey("member.view_items"));
		Assert.False(LocalizationCatalog.English.ContainsKey("member.hide_items"));
		Assert.False(LocalizationCatalog.Chinese.ContainsKey("member.view_items"));
		Assert.False(LocalizationCatalog.Chinese.ContainsKey("member.hide_items"));
		Assert.True(LocalizationCatalog.English.ContainsKey("member.open_backpack"));
		Assert.True(LocalizationCatalog.Chinese.ContainsKey("member.open_backpack"));
	}

	[Fact]
	public void TheWindowTitleUsesTheGamesOfficialChineseName()
	{
		// The official Chinese name is 未知伤亡 (user correction, 2026-09-27), not the reversed 伤亡未知 the
		// catalogue shipped with; the window title is where the player reads it.
		var title = LocalizationCatalog.Chinese["window.title"];

		Assert.Equal("未知伤亡：联机", title);
	}
}
