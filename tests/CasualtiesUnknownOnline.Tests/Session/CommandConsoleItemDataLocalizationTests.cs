using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class CommandConsoleItemDataLocalizationTests
{
	[Theory]
	[InlineData("id 4101")]
	[InlineData("slot 1")]
	[InlineData("cursor")]
	[InlineData("@s")]
	public void MissingPathsAreRefusalsForEveryTarget(string target)
	{
		var (console, _) = Scene();
		var line = Run(console, $"/data get {target} Liquids[-2].Amount");
		Assert.Equal(ConsoleLineKind.Error, line.Kind);
		Assert.Contains("#4101 waterbottle: Liquids[-2].Amount", line.Text);
		Assert.Contains("'Liquids' 有 1 个元素，索引 [-2] 超出范围", line.Text);
	}

	[Fact]
	public void PartialMatchesStillPrintTheValueAndTheFailedItem()
	{
		var (console, _) = Scene();
		var line = Run(console, "/data get @s Liquids[-1].Amount");
		Assert.Equal(ConsoleLineKind.Success, line.Kind);
		Assert.Contains("#4101 waterbottle: Liquids[-1].Amount = 250f", line.Text);
		Assert.Contains("#4102 bandage: Liquids[-1].Amount", line.Text);
		Assert.Contains("有 0 个元素，索引 [-1] 超出范围", line.Text);
	}

	[Theory]
	[InlineData("get id 4101 Liquids[]", "Liquids[]", 9, "不支持通配符 []")]
	[InlineData("remove cursor Liquids[{LiquidId:'water'}]", "Liquids[{LiquidId:'water'}]", 9, "不支持过滤器")]
	[InlineData("modify @s slot 1 Liquids[bad] set 1", "Liquids[bad]", 9, "列表索引必须是整数")]
	[InlineData("get slot 1 Liquids[0", "Liquids[0", 10, "右方括号")]
	[InlineData("remove id 4101 Liquids[2147483648]", "Liquids[2147483648]", 9, "列表索引超出整数范围")]
	[InlineData("get @s [0]", "[0]", 1, "请先填写字段名")]
	[InlineData("modify id 4101 Liquids. set 1", "Liquids.", 8, "结尾的点号")]
	[InlineData("get slot 1 Liquids..Amount", "Liquids..Amount", 9, "需要填写字段名")]
	[InlineData("remove id 4101 Liquids[0]Amount", "Liquids[0]Amount", 11, "应为“.”或“[”")]
	[InlineData("get id 4101 Components.''", "Components.''", 12, "字段名不能为空")]
	[InlineData("modify id 4101 \"\" set {}", "", 1, "字段名不能为空")]
	[InlineData("get cursor Components.'A", "Components.'A", 14, "引号和转义字符")]
	[InlineData("remove slot 1 Components.\"\\q\"", "Components.\"\\q\"", 15, "引号和转义字符")]
	public void InvalidPathReportsItsOwnPositionAndLocalizedCorrectionWithoutWriting(string command, string path, int position, string expected)
	{
		var (console, local) = Scene();
		var line = Run(console, "/data " + command);
		Assert.Equal(ConsoleLineKind.Error, line.Kind);
		Assert.Contains($"NBT 路径“{path}”第 {position} 个字符", line.Text);
		Assert.Contains(expected, line.Text);
		Assert.DoesNotContain("The path is not an NBT path", line.Text);
		Assert.Empty(local.Written);
	}

	[Theory]
	[InlineData("modify slot -1 Condition set 1f")]
	[InlineData("merge id invalid {}")]
	[InlineData("remove badtarget Condition")]
	public void InvalidWriteTargetsSuggestAnItemInsteadOfAReadCommand(string command)
	{
		var (console, local) = Scene();
		var line = Run(console, "/data " + command);
		Assert.Equal(ConsoleLineKind.Error, line.Kind);
		Assert.Contains("写入目标", line.Text);
		Assert.DoesNotContain("/data get", line.Text);
		Assert.Empty(local.Written);
	}

	[Theory]
	[InlineData("get id 4101 Condition.Amount", "'Condition' 是浮点数，不是复合标签")]
	[InlineData("get id 4101 Favourited[0]", "'Favourited' 是布尔值，不是列表")]
	[InlineData("get id 4101 Components.Unknown", "现有键：无")]
	[InlineData("modify id 4101 Unknown set 1", "set 只能替换已有值；请用 merge 添加键")]
	[InlineData("modify id 4101 Condition merge {}", "merge 只能合并到复合标签中")]
	[InlineData("modify id 4101 Components merge 1", "modify merge 需要复合标签，收到的是整数")]
	[InlineData("modify id 4101 Condition append 1", "只能向列表添加元素")]
	[InlineData("modify id 4101 Liquids insert 2 {}", "insert 允许的范围是 0 到 1")]
	[InlineData("remove id 4101 Liquids[0].Missing", "现有键：LiquidId, Amount")]
	public void TreeFailuresKeepTheFieldNamesAndDoNotWrite(string command, string expected)
	{
		var (console, local) = Scene();
		var line = Run(console, "/data " + command);
		Assert.Equal(ConsoleLineKind.Error, line.Kind);
		Assert.Contains(expected, line.Text);
		Assert.Empty(local.Written);
	}

	[Fact]
	public void LocationsAndEditsAreTranslatedWithoutChangingSnbt()
	{
		var (console, local) = Scene();
		var item = Run(console, "/data get id 4101");
		Assert.Contains("#4101 waterbottle [由 player-1001 携带，槽位 1] 版本", item.Text);
		Assert.Contains("Liquids:[{LiquidId:\"water\",Amount:250f}]", item.Text);
		Assert.Contains("#4102 bandage [槽位 2]", Run(console, "/data get").Text);

		var removed = Run(console, "/data remove id 4101 Liquids[-1]");
		Assert.Contains("Liquids[-1] {LiquidId:\"water\",Amount:250f} -> 已移除", removed.Text);
		var inserted = Run(console, "/data modify id 4101 Liquids append {LiquidId:'water',Amount:25f}");
		Assert.Contains("已在 Liquids[0] 插入 {LiquidId:\"water\",Amount:25f}", inserted.Text);
		var zero = Run(console, "/data modify id 4101 Condition set 0f");
		Assert.Contains("Condition 1f -> 0f", zero.Text);
		Assert.Contains("已写入并同步物品状态", zero.Text);
		Assert.Contains("耐久度已归零", zero.Text);
		Assert.Equal(0f, local.Held(4101)!.Condition);
	}

	private static (ICommandControl Console, FakeLocalItemAccess Local) Scene()
	{
		var local = new FakeLocalItemAccess { Cursor = LocalCursorItemKind.Resolved, CursorInstanceId = 4101 };
		var (host, _) = CreateSession(services =>
		{
			services.Replace(ServiceDescriptor.Singleton<ILocalItemAccess>(local));
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LocalizationOptions>>(new MutableOptionsMonitor<LocalizationOptions>(new() { Language = "zh" })));
		});
		var bottle = Item(4101, FakeItemState.WaterBottle, slot: 1);
		bottle.Liquids = [new LiquidStackMsg { LiquidId = "water", Amount = 250f }];
		var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
		foreach (var item in new[] { bottle, Item(4102, FakeItemState.Bandage, slot: 2) })
		{
			local.Hold(item);
			Assert.True(kernel.TrySpawnCarried(HostId, item.InstanceId, item.ItemId, item, out _, out _));
		}

		return (host.Services.GetRequiredService<ICommandControl>(), local);
	}

	private static ConsoleLine Run(ICommandControl console, string command)
	{
		Assert.True(console.TryExecute(command));
		return console.Lines[^1];
	}
}
