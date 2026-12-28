using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

/// <summary>Exercise actual reports, per-recipient snapshots and loss recovery over simulated links.</summary>
[Trait("Category", "Integration")]
public class RecipeUnlockBackfillTests
{
	/// <summary>
	/// One native recipe table per node. The adapter's table is a per-process
	/// static, so a single shared fake would make "the host's set" and "the
	/// guest's set" the same object and every assertion below would prove nothing.
	/// </summary>
	private sealed class NodeRecipeTables
	{
		private readonly Dictionary<ulong, FakeNativeWorldFacts> _byNode = [];

		internal INativeWorldFacts For(IServiceProvider provider) =>
			Table(provider.GetRequiredService<ISessionControl>().LocalSteamId);

		internal FakeNativeWorldFacts Table(ulong steamId)
		{
			if (!_byNode.TryGetValue(steamId, out var table))
			{
				table = new FakeNativeWorldFacts();
				// A live recipe table is never EMPTY, and the difference matters to the host's
				// identity check on a reported unlock: seed the small table these cases read
				// indices from (0..19), so "this host's table has no such recipe" is a statement
				// about a table rather than about a fake nobody filled in.
				var rows = new List<Runtime.Persistence.SaveRecipeUnlockRow>();
				for (var index = 0; index < 20; index++)
				{
					rows.Add(new Runtime.Persistence.SaveRecipeUnlockRow { Index = index, MadeBefore = false, IntValue = 5 });
				}

				table.SeedRunFields(1f, 1f, 0f, [.. rows]);
				_byNode[steamId] = table;
			}

			return table;
		}
	}

	private static ItemSimWorld Create(NodeRecipeTables tables)
	{
		var w = ItemSimWorld.Create(services => services.AddSingleton(tables.For));
		BindNativeTableWrites(w, tables);
		return w;
	}

	/// <summary>
	/// The adapter's write, in the sim's terms: <c>RecipeUnlockApply</c> sets
	/// <c>Recipes.recipes[idx].INT = 0</c> when the Runtime raises an unlock, and
	/// the port reads that same table — so a side that applies an unlock must see
	/// it in its own fake. Without this the host's merge would re-learn an index
	/// it had just applied, and a guest could never prove the host's set carries
	/// its unlock.
	/// </summary>
	private static void BindNativeTableWrites(ItemSimWorld w, NodeRecipeTables tables)
	{
		foreach (var node in new[] { w.Host, w.G1, w.G2 })
		{
			var table = tables.Table(node.SteamId);
			var craft = node.Services.GetRequiredService<ICraftControl>();
			craft.RecipeUnlockReceived += table.SeedUnlockedRecipe;
			craft.RecipeUnlockSetReceived += set =>
			{
				foreach (var index in set)
				{
					table.SeedUnlockedRecipe(index);
				}
			};
		}
	}

	private static RecipeProgress Progress(TestNode host) => host.Services.GetRequiredService<ItemKernelAuthority>().Recipes;

	private static string[] Owners(TestNode host, TestNode node) =>
		host.Services.GetRequiredService<ITransportIdentity>().CharacterOwners(node.SteamId);

	private static RecipeUnlockSnapshotMsg Pending(ulong epoch, params int[] indexes) => new()
	{
		RunEpoch = epoch,
		Pending = [.. indexes.Select(index => new RecipeUnlockMsg
		{
			RunEpoch = epoch,
			RecipeIndex = index,
			ReadId = Guid.NewGuid().ToString("N"),
		})],
	};

	private static void Share(TestNode node, bool enabled) =>
		node.Services.GetRequiredService<IOptionsMonitor<HostRulesOptions>>().CurrentValue.ShareBlueprintUnlocks = enabled;

	private static void GuestUnlocks(TestNode guest, int recipeIndex) =>
		guest.Services.GetRequiredService<ICraftControl>().SendRecipeUnlock(recipeIndex);

	private static ulong RunEpoch(TestNode node) => node.Services.GetRequiredService<ItemKernelAuthority>().CurrentRunEpoch.Value;

	/// <summary>A live count of one message id the HOST received — the sim world records the guests' frames only.</summary>
	private static Func<int> HostReceives(ItemSimWorld w, NetMsg msg)
	{
		var count = 0;
		w.Host.Transport.MessageReceived += (_, frame) =>
		{
			if ((NetMsg)frame[0] == msg)
			{
				count++;
			}
		};
		return () => count;
	}

	/// <summary>Put the entering member in the world so the entry group fires.</summary>
	private static void EnterWorld(ItemSimWorld w) =>
		w.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");

	[Fact]
	public void UnconfirmedUnlock_StopsAfterTheBudget_InsteadOfReReportingForever()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		tables.Table(w.G1.SteamId).SeedUnlockedRecipe(9);
		var hostSets = HostReceives(w, NetMsg.RecipeUnlockSnapshot);
		tables.Table(w.Host.SteamId).CaptureRunFieldsFailure = "table not ready";

		// No verified index can be acknowledged while the host has no native table.
		w.Driver.Network.SetFaults(w.G1.SteamId, w.Host.SteamId, new LinkFaults { Down = true });
		GuestUnlocks(w.G1, 9);
		w.Driver.Tick(33);
		w.Driver.Network.ClearFaults(w.G1.SteamId, w.Host.SteamId);

		for (var window = 0; window < 4; window++)
		{
			w.Driver.Tick(61_000);
		}

		// Three windows re-report (the per-index budget); the fourth finds it spent,
		// drops the index by name and sends nothing — rather than dripping one
		// message a minute for the rest of the session.
		Assert.Equal(3, hostSets());
	}

	[Fact]
	public void ANewUnlock_AfterTheBudgetIsSpent_ReArmsTheFallback()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		tables.Table(w.G1.SteamId).SeedUnlockedRecipe(9);
		var hostSets = HostReceives(w, NetMsg.RecipeUnlockSnapshot);
		tables.Table(w.Host.SteamId).CaptureRunFieldsFailure = "table not ready";

		w.Driver.Network.SetFaults(w.G1.SteamId, w.Host.SteamId, new LinkFaults { Down = true });
		GuestUnlocks(w.G1, 9);
		w.Driver.Tick(33);
		w.Driver.Network.ClearFaults(w.G1.SteamId, w.Host.SteamId);
		for (var window = 0; window < 4; window++)
		{
			w.Driver.Tick(61_000);
		}

		Assert.Equal(3, hostSets());

		tables.Table(w.Host.SteamId).CaptureRunFieldsFailure = null;
		// A later unlock is a new fact with its own budget: it arms a fresh window.
		tables.Table(w.G1.SteamId).SeedUnlockedRecipe(12);
		GuestUnlocks(w.G1, 12);
		w.Driver.Tick(33);
		w.Driver.Tick(61_000);

		Assert.Equal(4, hostSets());
	}

	[Fact]
	public void LateJoiner_ReceivesTheHostsUnlockedSetOnEntry_WithoutAlerts()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		Progress(w.Host).Shared.Add(3);
		Progress(w.Host).Shared.Add(7);

		var applied = new List<IReadOnlyList<int>>();
		var alerts = 0;
		var guestCraft = w.G1.Services.GetRequiredService<ICraftControl>();
		guestCraft.RecipeUnlockSetReceived += set => applied.Add(set);
		guestCraft.RecipeUnlockReceived += _ => alerts++;

		EnterWorld(w);
		w.Driver.Tick(33);

		Assert.Equal<int>([3, 7], Assert.Single(applied));
		Assert.Equal(0, alerts); // a backfill is not a learn: no per-recipe alert
		Assert.Equal(1, w.ReceivedCount(w.G1, NetMsg.RecipeUnlockSnapshot));
	}

	[Fact]
	public void EmptyUnlockSet_IsNotSent()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);

		var applied = new List<IReadOnlyList<int>>();
		w.G1.Services.GetRequiredService<ICraftControl>().RecipeUnlockSetReceived += set => applied.Add(set);

		EnterWorld(w);
		w.Driver.Tick(33);

		Assert.Empty(applied);
		Assert.Equal(0, w.ReceivedCount(w.G1, NetMsg.RecipeUnlockSnapshot));
	}

	[Fact]
	public void UnlockMadeAfterTheEntry_RidesTheSixtySecondRepair()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		var applied = new List<IReadOnlyList<int>>();
		w.G1.Services.GetRequiredService<ICraftControl>().RecipeUnlockSetReceived += set => applied.Add(set);

		EnterWorld(w);
		w.Driver.Tick(33);
		Assert.Empty(applied);

		Progress(w.Host).Shared.Add(11);
		w.Host.Services.GetRequiredService<WorldEntryFanout>().SendInSessionRepair(w.G1.SteamId);
		w.Driver.Tick(33);

		Assert.Equal<int>([11], Assert.Single(applied));
	}

	[Fact]
	public void VerifiedHistory_IsIndependentOfTableAvailability()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		Progress(w.Host).Shared.Add(3);
		tables.Table(w.Host.SteamId).CaptureRunFieldsFailure = "no live world is present";

		EnterWorld(w);
		w.Driver.Tick(33);

		Assert.Equal(1, w.ReceivedCount(w.G1, NetMsg.RecipeUnlockSnapshot));
	}

	[Fact]
	public void SwallowedGuestUnlock_ConvergesThroughTheGuestsSetReReport()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		var hostLearned = new List<int>();
		w.Host.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += index => hostLearned.Add(index);

		// The guest's own table holds the unlock (the native use wrote INT = 0)
		// and the live report is swallowed by the lazy link.
		tables.Table(w.G1.SteamId).SeedUnlockedRecipe(9);
		w.Driver.Network.SetFaults(w.G1.SteamId, w.Host.SteamId, new LinkFaults { Down = true });
		GuestUnlocks(w.G1, 9);
		w.Driver.Tick(33);
		w.Driver.Network.ClearFaults(w.G1.SteamId, w.Host.SteamId);
		Assert.Empty(hostLearned);

		// Inside the window the fallback is silent (the live report just went
		// out); past it the guest reports the ABSOLUTE set, the host merges the
		// difference and relays it to the other members.
		w.Driver.Tick(59_000);
		Assert.Empty(hostLearned);
		w.Driver.Tick(2_000);

		Assert.Equal<int>([9], hostLearned);
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.RecipeUnlock));
	}

	[Fact]
	public void HostsSet_EndsTheGuestsReReport()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		tables.Table(w.G1.SteamId).SeedUnlockedRecipe(4);
		Progress(w.Host).Shared.Add(4); // this host already holds it
		var hostSets = HostReceives(w, NetMsg.RecipeUnlockSnapshot);

		w.Driver.Network.SetFaults(w.G1.SteamId, w.Host.SteamId, new LinkFaults { Down = true });
		GuestUnlocks(w.G1, 4);
		w.Driver.Tick(33);
		w.Driver.Network.ClearFaults(w.G1.SteamId, w.Host.SteamId);

		w.Driver.Tick(61_000); // the fallback's first report
		Assert.Equal(1, hostSets());

		// The host's own set (the repair group) carries the index — that is the
		// answer, so the window that follows reports nothing.
		w.Host.Services.GetRequiredService<WorldEntryFanout>().SendInSessionRepair(w.G1.SteamId);
		w.Driver.Tick(33);
		w.Driver.Tick(61_000);

		Assert.Equal(1, hostSets());
	}

	[Fact]
	public void HostMerge_RelaysOnlyTheIndicesItHadNotLearned()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		Progress(w.Host).Shared.Add(2);
		var hostLearned = new List<int>();
		w.Host.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += index => hostLearned.Add(index);

		// A guest reports its whole set: 2 is one this host already holds, 5 is new.
		var hostCraft = w.Host.Services.GetRequiredService<ICraftControl>();
		hostCraft.FireRecipeUnlockSnapshotReceived(w.G1.SteamId, Pending(RunEpoch(w.Host), 2, 5));
		w.Driver.Tick(33);

		Assert.Equal<int>([5], hostLearned);
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.RecipeUnlock));

		// The same set again costs one comparison and nothing else.
		hostCraft.FireRecipeUnlockSnapshotReceived(w.G1.SteamId, Pending(RunEpoch(w.Host), 2, 5));
		w.Driver.Tick(33);

		Assert.Equal<int>([5], hostLearned);
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.RecipeUnlock));
	}

	[Fact]
	public void HostWithoutALiveTable_DoesNotJudgeAGuestsSet()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		tables.Table(w.Host.SteamId).CaptureRunFieldsFailure = "no live world is present";
		var hostLearned = new List<int>();
		w.Host.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += index => hostLearned.Add(index);

		w.Host.Services.GetRequiredService<ICraftControl>().FireRecipeUnlockSnapshotReceived(w.G1.SteamId, Pending(RunEpoch(w.Host), 5));
		w.Driver.Tick(33);

		// No table to compare against means no judgment: nothing is applied and
		// nothing is relayed (the reporter's set comes back on the next cycle).
		Assert.Empty(hostLearned);
		Assert.Equal(0, w.ReceivedCount(w.G2, NetMsg.RecipeUnlock));
	}

	/// <summary>
	/// The census row's gap: the live report path applied AND RELAYED an index with no
	/// comparison against the HOST's own recipe table. What a RECEIVER did with it was
	/// already its own business — <c>RecipeUnlockApply</c> refuses an index its own table
	/// lacks — so what the bound removes is the host's missing decision and a relay every
	/// receiver drops, plus the one case where a receiver's table IS longer (two tables of
	/// different length in an admitted session).
	/// </summary>
	[Fact]
	public void AGuestReportingAnIndexThisHostsTableHasNot_IsRefusedAndNotRelayed()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		var hostLearned = new List<int>();
		var g2Learned = new List<int>();
		w.Host.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += index => hostLearned.Add(index);
		w.G2.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += index => g2Learned.Add(index);

		GuestUnlocks(w.G1, 999);
		w.Driver.Tick(33);

		Assert.Empty(hostLearned);
		Assert.Empty(g2Learned);
		Assert.Equal(0, w.ReceivedCount(w.G2, NetMsg.RecipeUnlock));
	}

	/// <summary>The control: the same path with an index the host's table DOES have is untouched.</summary>
	[Fact]
	public void AGuestReportingAnIndexThisHostsTableHas_IsAppliedAndRelayed()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		var hostLearned = new List<int>();
		w.Host.Services.GetRequiredService<ICraftControl>().RecipeUnlockReceived += index => hostLearned.Add(index);

		GuestUnlocks(w.G1, 7);
		w.Driver.Tick(33);

		Assert.Equal<int>([7], hostLearned);
		Assert.Equal(1, w.ReceivedCount(w.G2, NetMsg.RecipeUnlock));
	}

	[Fact]
	public void UnreadableTable_DefersValidationUntilRetry()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		tables.Table(w.Host.SteamId).CaptureRunFieldsFailure = "no live world";
		GuestUnlocks(w.G1, 11);
		w.Driver.Tick(33);
		Assert.Empty(Progress(w.Host).Shared);
		tables.Table(w.Host.SteamId).CaptureRunFieldsFailure = null;
		w.Driver.Tick(61_000);
		Assert.Contains(11, Progress(w.Host).Shared);
	}

	[Fact]
	public void PersonalRead_StaysPrivateOnRetry_AnotherCopyCanTeachTheParty()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		var progress = Progress(w.Host);
		Share(w.Host, false);
		GuestUnlocks(w.G1, 7);
		w.Driver.Tick(33);
		Assert.Contains(7, progress.Personal(Owners(w.Host, w.G1), false)!.Blueprints);
		Assert.Empty(progress.Shared);
		Assert.Empty(tables.Table(w.Host.SteamId).UnlockedRecipes);
		Share(w.Host, true);
		w.G1.Services.GetRequiredService<ICraftControl>().SendRecipeUnlockSetToHost();
		w.Driver.Tick(33);
		Assert.Empty(progress.Shared);
		Assert.Empty(tables.Table(w.G2.SteamId).UnlockedRecipes);
		GuestUnlocks(w.G1, 7);
		w.Driver.Tick(33);
		Assert.Contains(7, progress.Shared);
		Assert.Contains(7, tables.Table(w.G2.SteamId).UnlockedRecipes);
	}

	[Fact]
	public void OffOnOff_EntryReturnsSharedAndOnlyTheRecipientsPersonalHistory()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		Share(w.Host, false);
		GuestUnlocks(w.Host, 2);
		GuestUnlocks(w.G1, 9);
		w.G1.Services.GetRequiredService<ICraftControl>().RecordFirstCraft(6);
		w.Driver.Tick(33);
		Share(w.Host, true);
		GuestUnlocks(w.Host, 3);
		w.Driver.Tick(33);
		Share(w.Host, false);
		var progress = Progress(w.Host);
		var view = progress.ForRecipient(RunEpoch(w.Host), Owners(w.Host, w.G1));
		Assert.Equal<int>([3], view.RecipeIndexes);
		Assert.Equal<int>([9], view.PrivateRecipeIndexes);
		Assert.Equal<int>([6], view.MadeBeforeIndexes);
		var host = progress.ForRecipient(RunEpoch(w.Host), Owners(w.Host, w.Host));
		Assert.Equal<int>([2], host.PrivateRecipeIndexes);
		Assert.Empty(host.MadeBeforeIndexes);
		var late = progress.ForRecipient(RunEpoch(w.Host), Owners(w.Host, w.G2));
		Assert.Equal<int>([3], late.RecipeIndexes);
		Assert.Empty(late.PrivateRecipeIndexes);
		Assert.Empty(late.MadeBeforeIndexes);
	}

	[Fact]
	public void HostDoesNotPublishNativeZeroCostsOrAcceptInjectedSnapshotSets()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		tables.Table(w.Host.SteamId).SeedUnlockedRecipe(3);
		var craft = w.Host.Services.GetRequiredService<ICraftControl>();
		craft.FireRecipeUnlockSnapshotReceived(w.G1.SteamId, new RecipeUnlockSnapshotMsg
		{
			RunEpoch = RunEpoch(w.Host),
			RecipeIndexes = [6],
			PrivateRecipeIndexes = [5],
			MadeBeforeIndexes = [4],
		});
		EnterWorld(w);
		w.Driver.Tick(33);
		Assert.Empty(Progress(w.Host).Shared);
		Assert.Empty(Progress(w.Host).Capture().Players);
		Assert.Empty(tables.Table(w.G1.SteamId).UnlockedRecipes);
	}

	[Fact]
	public void NewRunClearsBothScopesAndRejectsPriorRunReports()
	{
		var tables = new NodeRecipeTables();
		using var w = Create(tables);
		var epoch = RunEpoch(w.Host);
		var progress = Progress(w.Host);
		progress.Shared.Add(3);
		progress.Personal(Owners(w.Host, w.G1), true)!.Blueprints.Add(5);
		w.Host.Services.GetRequiredService<ItemKernelAuthority>().ResetSessionState();
		var craft = w.Host.Services.GetRequiredService<ICraftControl>();
		var old = Pending(epoch, 9);
		craft.FireRecipeUnlockReceived(w.G1.SteamId, old.Pending[0]);
		craft.FireRecipeUnlockSnapshotReceived(w.G1.SteamId, old);
		Assert.Empty(progress.Shared);
		Assert.Empty(progress.Capture().Players);
	}
}
