using System.Reflection;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public class ItemStateRefusalContractTests
{
	[Theory]
	[InlineData("{Typo:1}", "item.answer.unknown_field", "字段“Typo”")]
	[InlineData("{Condition:-1,Favourited:false,Liquids:[],Components:{}}", "item.answer.nonnegative", "Condition 必须")]
	[InlineData("{Condition:-1e-50d,Favourited:false,Liquids:[],Components:{}}", "item.answer.nonnegative", "Condition 必须")]
	[InlineData("{Condition:1e39d,Favourited:false,Liquids:[],Components:{}}", "item.answer.nonnegative", "Condition 必须")]
	[InlineData("{Condition:2147483648L,Favourited:false,Liquids:[],Components:{}}", "item.answer.nonnegative", "Condition 必须")]
	[InlineData("{Condition:1,Favourited:false,Liquids:[{LiquidId:'water',Amount:-1}],Components:{}}", "item.answer.liquid_amount", "Liquids[0].Amount")]
	[InlineData("{Condition:1,Favourited:false,Liquids:[{}],Components:{}}", "item.answer.liquid_id", "Liquids[0] 中的 LiquidId")]
	[InlineData("{Condition:1,Favourited:false,Liquids:[],Components:{Missing:{}}}", "item.answer.unknown_component", "组件“Missing”")]
	public void InvalidFieldsAreRejectedWithDataTheReaderCanTranslate(string text, string key, string expected)
	{
		var type = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Items.ItemStateDocument", throwOnError: true)!;
		var bind = type.GetMethod("TryBind", BindingFlags.NonPublic | BindingFlags.Static)!;
		Assert.True(SnbtParser.TryParse(text, out var document, out var error), error);
		// Each failure precedes the first Unity call. No prefab or live component is required.
		var capture = new CharacterItemMsg { ItemId = "bandage", Condition = 1f };
		object?[] args = [null, capture, document, null, null];
		Assert.False((bool)bind.Invoke(null, args)!);
		Assert.Same(capture, args[3]);
		var refusal = Assert.IsType<GrantRefusal>(args[4]);
		Assert.Equal(key, refusal.Key);
		var reader = new LocalizationService(new MutableOptionsMonitor<LocalizationOptions>(new() { Language = "zh" }));
		var rendered = reader.Format(refusal.Key, [.. refusal.Args]);
		Assert.Contains(expected, rendered);
		Assert.DoesNotContain(refusal.Text, rendered);
	}
}
