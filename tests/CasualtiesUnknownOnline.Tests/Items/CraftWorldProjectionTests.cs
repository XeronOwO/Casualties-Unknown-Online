using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

[Trait("Category", "Integration")]
public class CraftWorldProjectionTests
{
	private static CharacterItemMsg WorldItem(ulong id, float condition = 1f) =>
		new() { InstanceId = id, ItemId = "cloth", Condition = condition };

	private static CraftEntryMsg Destroyed(ulong id) =>
		new() { Disposition = CraftEntryDisposition.Destroyed, Item = WorldItem(id) };

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void FailedCraft_ConsumesEachFloorMaterialOnce(bool hostCrafts)
	{
		var log = new RecordingLogger<ItemKernelAuthority>();
		using var w = ItemSimWorld.Create(services => services.AddSingleton<ILogger<ItemKernelAuthority>>(log));
		var materials = new ulong[] { 42, 43 };
		foreach (var id in materials)
		{
			w.Spawn(w.G1, id, WorldItem(id));
		}

		var report = new CraftReportMsg { Kind = CraftOperationKind.Craft, Entries = [.. materials.Select(Destroyed)] };
		(hostCrafts ? w.Host : w.G1).Services.GetRequiredService<ICraftControl>().ReportCraft(report);
		w.Driver.Tick(33);

		foreach (var id in materials)
		{
			Assert.False(w.HostTable(id));
			Assert.Equal(ItemLocationKind.Terminal, w.KernelRow(id)?.Location.Kind);
		}
		Assert.False(log.HasWarning("destroy rejected"), string.Join("\n", log.Entries.Select(e => e.Message)));
		Assert.Equal(materials, w.DestroyedIds(w.G2));
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.CraftReport));
	}

	[Fact]
	public void EarlyAndRepeatedRelays_LeaveWorldChangesToTheCommittedBatch()
	{
		using var w = ItemSimWorld.Create();
		w.Spawn(w.G1, 42, WorldItem(42));
		w.Spawn(w.G1, 43, WorldItem(43));
		w.Driver.Tick(33);
		var observer = w.G2.Services.GetRequiredService<IItemControl>();
		var receiver = w.G2.Services.GetRequiredService<ICraftControl>();
		var corrections = new List<CharacterItemMsg>();
		observer.ItemCorrectionReceived += corrections.Add;
		var spent = Destroyed(42);
		spent.ApplyKind = CraftApplyKind.WorldDestroy;
		var retained = new CraftEntryMsg
		{
			Disposition = CraftEntryDisposition.Changed,
			Item = WorldItem(43, 0.6f),
			ApplyKind = CraftApplyKind.WorldCorrection
		};
		var report = new CraftReportMsg { OwnerSteamId = w.G1.SteamId, Entries = [spent, retained] };

		receiver.FireCraftReportReceived(w.Host.SteamId, report);
		Assert.Empty(w.DestroyedIds(w.G2));
		Assert.Empty(corrections);
		Assert.True(observer.IsWorldItemRegistered(42));
		Assert.Equal(1f, observer.FindJudgedItem(43)?.Data.Condition);

		w.Craft(w.G1, report);
		w.Driver.Tick(33);
		receiver.FireCraftReportReceived(w.Host.SteamId, report);
		Assert.Equal(42ul, Assert.Single(w.DestroyedIds(w.G2)));
		Assert.False(observer.IsWorldItemRegistered(42));
		Assert.Equal(0.6f, observer.FindJudgedItem(43)?.Data.Condition);
		var correction = Assert.Single(corrections);
		Assert.Equal(43ul, correction.InstanceId);
		Assert.Equal(0.6f, correction.Condition);
	}
}
