using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class PlayerConnectionRebindTests
{
	[Fact]
	public void InventoryAndConnection_ChangeTogetherOrNotAtAll()
	{
		var host = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		var guest = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		Assert.True(host.TryUpdatePlayerStatus(1, new(2, true, true), out _, out _));
		Assert.True(host.TryUpdatePlayerStatus(1, new(3, true, true), out _, out _));
		Assert.True(host.TrySpawnCarried(2, 42, "lantern", new() { InstanceId = 42, ItemId = "lantern" }, out _, out _));
		Assert.True(guest.Restore(host.CreateCheckpoint()).Success);
		var batches = new List<CommittedBatch>();
		host.BatchCommitted += batches.Add;

		var premature = new RebindPlayerCommand(host.NextOperationId(), new(1), host.CurrentRunEpoch, AuthorityKind.HostOnly, 2, 3);
		Assert.False(host.TryExecuteHostCommand(premature, 1, "rebind", out _, out var rejection));
		Assert.Equal(RejectionReason.Conflict, rejection!.Reason);
		Assert.False(host.TryReassignOwner(1, 1, 3, () => { }, out _));
		Assert.Empty(batches);
		Assert.True(host.OwnsCarriedItem(2, 42));

		Assert.True(host.TryReassignOwner(1, 2, 3, () => { }, out var moved));
		Assert.Equal(1, moved);
		var batch = Assert.Single(batches);
		Assert.True(guest.Apply(KernelWireMapper.FromWireBatch(KernelWireMapper.ToWireBatch(batch), batch.RunEpoch)).Success);
		foreach (var side in new[] { host, guest })
		{
			Assert.True(side.OwnsCarriedItem(3, 42));
			Assert.DoesNotContain(side.QueryPlayers()!.Players, p => p.SteamId == 2);
		}
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void EmptyInventory_ReplaysEachReplacementAndClearsOnlyTheOldCarry(bool carrier)
	{
		var host = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		var guest = new ItemKernelAuthority(NullLogger<ItemKernelAuthority>.Instance);
		var original = new PlayerState(2, true, true, Skills: new(2, 3, 4, 5, 6, 7))
		{
			LastRebuilderTreatment = new(8, 1, 0, FleshRebuilderEffect.RestoreFace, 0, 1),
		};
		var offline = new PlayerState(9, false, false);
		foreach (var player in new PlayerState[] { new(1, true, true), original, new(3, true, true), offline })
		{
			Assert.True(host.TryUpdatePlayerStatus(1, player, out _, out _));
		}
		Assert.True(host.TrySetPlayerCarry(1, carrier ? 2ul : 1ul, carrier ? 1ul : 2ul, out _, out _));
		Assert.True(guest.Restore(host.CreateCheckpoint()).Success);
		var batches = new List<CommittedBatch>();
		host.BatchCommitted += batches.Add;

		Assert.True(host.TryReassignOwner(1, 2, 3, () => { }, out var first));
		Assert.True(host.TryReassignOwner(1, 3, 4, () => { }, out var second));
		Assert.True(host.TryReassignOwner(1, 3, 4, () => { }, out _));
		Assert.Equal(0, first);
		Assert.Equal(0, second);
		Assert.Equal(2, batches.Count);
		foreach (var batch in batches)
		{
			var replay = KernelWireMapper.FromWireBatch(KernelWireMapper.ToWireBatch(batch), batch.RunEpoch);
			Assert.True(guest.Apply(replay).Success);
		}
		foreach (var side in new[] { host, guest })
		{
			var players = side.CreateCheckpoint().Players!.Players.OrderBy(p => p.SteamId).ToArray();
			Assert.Equal(3, players.Length);
			Assert.Equal(new PlayerState(1, true, true), players[0]);
			Assert.Equal(original with { SteamId = 4 }, players[1]);
			Assert.Equal(offline, players[2]);
		}
	}
}
