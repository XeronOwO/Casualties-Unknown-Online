using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ConsoleCommandTreeTests
{
	[Fact]
	public void RegisteredPathKeepsTheDeclaredSourcesAndRequiresBothValues()
	{
		var syntax = new CommandSyntax(CommandArgument.Value("who", CommandArgumentKind.Selector),
			CommandArgument.Value("item", CommandArgumentKind.ResourceLocation));
		Assert.True(ConsoleCommandTree.TryCompile([syntax], out var paths, out _));
		var tree = Assert.Single(paths);

		Assert.Equal(2, tree.Nodes.Count);
		Assert.Equal(CommandArgumentKind.Selector, tree.GetNode(0)!.Kind);
		Assert.Equal(CommandArgumentKind.ResourceLocation, tree.GetNode(1)!.Kind);
		Assert.False(tree.Accepts(["@s"], alreadyBound: false));
		Assert.True(tree.Accepts(["@s", "casualties_unknown:bandage"], alreadyBound: false));
	}

	[Fact]
	public void GetNode_OutOfRangeReturnsNull()
	{
		var tree = new ConsoleCommandTree([CommandArgument.Value("name")]);

		Assert.Null(tree.GetNode(1));
		Assert.Null(tree.GetNode(-1));
	}

	[Fact]
	public void LiteralPrefixIsOnlyAcceptedWhileEditing()
	{
		var tree = new ConsoleCommandTree([CommandArgument.Literal("set")]);

		Assert.Equal(1, tree.MatchedCount(["se"], partial: true));
		Assert.Equal(0, tree.MatchedCount(["se", "extra"], partial: true));
		Assert.False(tree.Accepts(["se"], alreadyBound: false));
		Assert.True(tree.Accepts(["SET"], alreadyBound: true));
	}
}
