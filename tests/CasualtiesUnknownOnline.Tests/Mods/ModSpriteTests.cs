using System;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class ModSpriteTests
{
	[Theory]
	[InlineData(1)]
	[InlineData(16)]
	[InlineData(1024)]
	public void PathRoundTripsAtAnExplicitScale(int scale)
	{
		var path = ModSprite.Embedded("kit.dressing.png", scale);
		Assert.True(ModSprite.TryParseEmbedded(path, out var name, out var pixelsPerUnit));
		Assert.Equal("kit.dressing.png", name);
		Assert.Equal(scale, pixelsPerUnit);
		IModItemVisual visual = new ModItemVisual { BaseSpritePath = path };
		Assert.Equal(path, visual.BaseSpritePath);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("x:y")]
	[InlineData("../kit.png")]
	[InlineData("kit\\test.png")]
	[InlineData("kit\0.png")]
	public void ReferenceUsesOneManifestName(string name)
	{
		Assert.Throws<ArgumentException>(() => ModSprite.Embedded(name));
		Assert.False(ModSprite.TryParseEmbedded("embedded:16:" + name, out _, out _));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(1025)]
	public void InvalidScaleCannotEnterAReference(int scale)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => ModSprite.Embedded("kit.png", scale));
		Assert.False(ModSprite.TryParseEmbedded($"embedded:{scale}:kit.png", out _, out _));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("Sprites/droplet")]
	[InlineData("embedded:kit.png")]
	[InlineData("embedded:1.5:kit.png")]
	[InlineData("embedded:16:")]
	public void NativeOrBrokenReferencesAreNotEmbedded(string? path)
	{
		Assert.False(ModSprite.TryParseEmbedded(path, out _, out _));
	}

	[Fact]
	public void ReaderUsesOnlyTheRegisteringAssemblyAndChecksDimensions()
	{
		var owner = typeof(ModSpriteTests).Assembly;
		var bytes = ModPngResource.Read(owner, "kit.dressing.png");
		Assert.NotNull(bytes);
		Assert.Null(ModPngResource.Read(typeof(ModItemVisual).Assembly, "kit.dressing.png"));
		Assert.Null(ModPngResource.Read(owner, "KIT.DRESSING.PNG"));
		Assert.True(ModPngResource.ValidHeader(bytes));
		Assert.False(ModPngResource.ValidHeader(bytes[..32]));
		bytes[18] = 2;
		bytes[19] = 1;
		Assert.False(ModPngResource.ValidHeader(bytes));
		bytes[0] = 0;
		bytes[18] = 0;
		Assert.False(ModPngResource.ValidHeader(bytes));
	}
}
