using System;
using System.IO;
using System.Linq;
using CasualtiesCraft;
using CasualtiesUnknownOnline.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CasualtiesCraftToolTests
{
	[Fact]
	public void SalvagePreservesThePartsAmountsAndOrderOfAllTwentySixDevices()
	{
		var recipes = SalvageSpec.Load();
		Assert.Equal(26, recipes.Count);
		Assert.Equal(25, recipes.Keys.Count(key => key.IsBuiltIn));
		var drops = recipes.Values.SelectMany(row => row.Parts).ToArray();
		Assert.All(drops, part => Assert.True(ContentId.Parse(part.Id).IsBuiltIn));
		Assert.Equal(83, drops.Sum(part => part.Count));
		Check("bundleofwires", 18, 0.9f);
		Check("circuitboard", 34, 0.9f);
		Check("flexiglass", 26, 0.5f);
		Check("lightbulb", 1, 0f);
		Check("plasticchunk", 4, 0.5f);

		var injector = recipes[ContentId.Parse("casualties_craft:quantitativeinjector")];
		Assert.Equal(new[] { "flexiglass", "flexiglass", "circuitboard" },
			injector.Parts.SelectMany(part => Enumerable.Repeat(ContentId.Parse(part.Id).Path, part.Count)));
		Assert.False(recipes.ContainsKey(ContentId.Parse("casualties_unknown:quantitativeinjector")));

		void Check(string path, int count, float condition)
		{
			var group = drops.Where(part => part.Id == "casualties_unknown:" + path).ToArray();
			Assert.Equal(count, group.Sum(part => part.Count));
			Assert.All(group, part => Assert.Equal(condition, part.Condition));
		}
	}

	[Theory]
	[InlineData("lcdscreen", "casualties_unknown:circuitboard", 1, 1f)]
	[InlineData("casualties_unknown:lcdscreen", "circuitboard", 1, 1f)]
	[InlineData("other:lcdscreen", "casualties_unknown:circuitboard", 1, 1f)]
	[InlineData("casualties_unknown:lcdscreen", "other:circuitboard", 1, 1f)]
	[InlineData("casualties_unknown:lcdscreen", "casualties_unknown:circuitboard", 0, 1f)]
	[InlineData("casualties_unknown:lcdscreen", "casualties_unknown:circuitboard", 1, float.NaN)]
	public void InvalidSalvageDefinitionsFailBeforeUse(string input, string output, int count, float condition)
	{
		var recipe = new SalvageSpec { Id = input, Parts = [new() { Id = output, Count = count, Condition = condition }] };
		Assert.Throws<InvalidDataException>(() => recipe.Validate());
	}

	[Theory]
	[InlineData(9, true, false, false)]
	[InlineData(10, true, true, false)]
	[InlineData(10, false, false, false)]
	[InlineData(10, true, false, true)]
	public void SalvageNeedsAnUnprotectedHeldItemAndEnoughIntelligence(int skill, bool held, bool favourite, bool allowed) =>
		Assert.Equal(allowed, SalvageSpec.CanCut(skill, held, favourite));

	[Theory]
	[InlineData(10)]
	[InlineData(20)]
	public void TheLastUseEmptiesThePackOrCutterExactly(int uses)
	{
		var condition = 1f;
		for (var i = 0; i < uses; i++)
		{
			Assert.True(condition > 0f);
			condition = ToolActions.AfterUse(condition, uses);
		}
		Assert.Equal(0f, condition);
	}
}
