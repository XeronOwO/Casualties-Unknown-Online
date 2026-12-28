using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class ModCatalogTests
{
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("manual.pdf")]
	[InlineData("file:///tmp/whatever")]
	[InlineData("javascript:alert(1)")]
	[InlineData("steam://run/0")]
	[InlineData("https://github.com@other.example/page")]
	[InlineData("https://example.org\\@github.com/page")]
	[InlineData("https://example.org/\nanything")]
	public void HideInvalidAndNonWebDestinations(string? address) => Assert.Null(ModWebsite.Parse(address));

	[Theory]
	[InlineData("https://github.com/owner/name", true)]
	[InlineData("https://WWW.NEXUSMODS.COM:443/game", true)]
	[InlineData("https://github.com:8443/page", false)]
	[InlineData("https://github.com.example.org", false)]
	[InlineData("https://notgithub.com", false)]
	[InlineData("https://mod.github.com", false)]
	[InlineData("http://github.com", false)]
	[InlineData("https://example.org/?target=https://github.com", false)]
	public void OnlyTrustExactDefaultOrigins(string address, bool trusted) =>
		Assert.Equal(trusted, ModWebsite.Parse(address)!.IsTrusted(""));

	[Fact]
	public void TrustOnlyTheChosenHostAndEffectivePort()
	{
		var first = ModWebsite.Parse("https://EXAMPLE.org/a/b?part=1")!;
		var sites = first.AddTrust("another.example:8443");
		Assert.Equal("another.example:8443,example.org:443", sites);
		Assert.Equal(sites, first.AddTrust(sites));
		Assert.True(ModWebsite.Parse("https://example.org:443/other")!.IsTrusted(sites));
		Assert.True(ModWebsite.Parse("https://another.example:8443/")!.IsTrusted(sites));
		Assert.False(ModWebsite.Parse("http://example.org/a/b")!.IsTrusted(sites));
		Assert.False(ModWebsite.Parse("https://sub.example.org")!.IsTrusted(sites));
		Assert.False(ModWebsite.Parse("https://example.org:8443")!.IsTrusted(sites));
	}

	[Fact]
	public void NameAndIdSearchDoNotDependOnDescriptionOrHavingAnEditor()
	{
		var mod = new ModListing("sample.chart", "星图 Star Atlas", "Telescope",
			typeof(ModCatalogTests).Assembly, null, null, false)
		{
			DeclaredName = "Night Sky",
		};
		Assert.True(mod.Matches("NIGHT"));
		Assert.True(mod.Matches(" "));
		Assert.True(mod.Matches(" star a "));
		Assert.True(mod.Matches("星图"));
		Assert.True(mod.Matches("PLE.CH"));
		Assert.False(mod.Matches("Telescope"));
	}
}
