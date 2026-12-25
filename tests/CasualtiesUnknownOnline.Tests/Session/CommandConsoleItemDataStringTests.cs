using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class CommandConsoleItemDataStringTests
{
	private const string SetLabel = "/data modify id 4101 Components.Tag.label set ";

	[Theory]
	[InlineData("\"two words\"", "two words")]
	[InlineData("'true'", "true")]
	[InlineData("\"1.2f\"", "1.2f")]
	[InlineData("\"\"", "")]
	[InlineData("\"casualties_unknown:water\"", "casualties_unknown:water")]
	[InlineData("\"a\\\"b\\\\c\\u0020d\"", "a\"b\\c d")]
	public void TypedValue_IsDecodedOnceBySnbt(string token, string expected)
	{
		var (editor, local) = Open();
		editor.SetInput(SetLabel + token);

		Assert.True(editor.Submit());
		Assert.Equal(expected, Assert.Single(local.Written).Components[0].Fields[0].StringValue);
	}

	[Theory]
	[InlineData("\"tw", "two words")]
	[InlineData("'tr", "true")]
	[InlineData("42", "42")]
	[InlineData("casualties_unknown:", "casualties_unknown:water")]
	[InlineData("a", "a\"b\\c")]
	public void Completion_InsertsTheSameLiteralThatCanBeTyped(string partial, string expected)
	{
		var (editor, local) = Open();
		editor.SetInput(SetLabel + partial);

		var suggestion = Assert.Single(editor.LiveSuggestions);
		var literal = SnbtWriter.Write(new SnbtString(expected));
		Assert.Equal(literal, suggestion.DisplayText);
		Assert.True(editor.CycleCompletion());
		Assert.Equal(SetLabel + literal, editor.Input);
		Assert.True(editor.Submit());
		Assert.Equal(expected, Assert.Single(local.Written).Components[0].Fields[0].StringValue);
	}

	[Theory]
	[InlineData("cursor", "append")]
	[InlineData("slot 1", "prepend")]
	[InlineData("@s slot 1", "INSERT '0'")]
	public void ListOperations_KeepOnlyTheSnbtValueQuoted(string target, string operation)
	{
		var (editor, local) = Open();
		editor.SetInput($"/data MODIFY {target} 'Components.Tag.tags' {operation} \"true\"");

		Assert.True(editor.Submit());
		Assert.Equal("true", Assert.Single(Assert.Single(local.Written).Components[0].Fields[1].StringList));
	}

	[Theory]
	[InlineData("modify id 4101 Components.Tag.label set true")]
	[InlineData("modify id 4101 Components.Tag.label set 'invalid\\q'")]
	[InlineData("modify id 4101 Components.Tag.label set 'two' 'words'")]
	[InlineData("modify id 4101 Favourited set \"true\"")]
	[InlineData("merge id 4101 '{Favourited:true}'")]
	public void WrongKindsAndMalformedValues_CannotWrite(string arguments)
	{
		var (editor, local) = Open();
		editor.SetInput("/data " + arguments);

		Assert.True(editor.Submit());
		Assert.Empty(local.Written);
	}

	[Fact]
	public void ModArguments_StillUseCommandQuoting()
	{
		const string line = "data modify id 4101 'some path' set \"two words\"";
		var command = new CommandDefinition("data", "", CommandPermission.Anyone, ConsoleCommandGate.Open, "", [],
			_ => default, OwnerModId: "fixture");

		Assert.True(command.TryBind(line, CommandLineTokenizer.Tokenize(line), out var values));
		Assert.Equal(["data", "modify", "id", "4101", "some path", "set", "two words"], values);
	}

	private static (ConsoleInputSession Editor, FakeLocalItemAccess Local) Open()
	{
		var item = Item(4101, "backpack", slot: 1);
		item.Components =
		[
			new ComponentStateMsg
			{
				TypeName = "Tag",
				Fields =
				[
					new ComponentFieldMsg { Name = "label", Kind = SaveableFieldKind.String, StringValue = "original" },
					new ComponentFieldMsg { Name = "tags", Kind = SaveableFieldKind.StringList },
				],
			},
		];
		var local = new FakeLocalItemAccess { Cursor = LocalCursorItemKind.Resolved, CursorInstanceId = item.InstanceId };
		local.Hold(item);
		var (host, _) = CreateSession(services =>
		{
			services.Replace(ServiceDescriptor.Singleton<ILocalItemAccess>(local));
			services.Replace(ServiceDescriptor.Singleton<IItemStateLanguage>(new TagLanguage()));
		});
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(kernel.TrySpawnCarried(HostId, item.InstanceId, item.ItemId, item, out _, out _));
		var editor = host.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		return (editor, local);
	}

	private sealed class TagLanguage : IItemStateLanguage
	{
		public bool TryDescribe(ItemData state, out SnbtValue document) => FakeItemStateLanguage.Instance.TryDescribe(state, out document);
		public bool TryDescribe(CharacterItemMsg capture, out SnbtValue document) => FakeItemStateLanguage.Instance.TryDescribe(capture, out document);
		public ItemStateSchema? DescribeDefinitionSchema(string definitionId) => FakeItemState.DefinitionSchema(definitionId);

		public ItemStateSchema DescribeSchema(ItemData state)
		{
			var label = new ItemStateScalarShape(ItemStateValueKind.String, ["two words", "true", "42", "casualties_unknown:water", "a\"b\\c"]);
			var tag = new ItemStateCompoundShape([new ItemStateKeyShape("label", label)]);
			var components = new ItemStateCompoundShape([new ItemStateKeyShape("Tag", tag)]);
			return new ItemStateSchema(new ItemStateCompoundShape([new ItemStateKeyShape("Components", components)]));
		}
	}
}
