using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

[Trait("Category", "Integration")]
public class ModWorldStateTests
{
	private const ulong HostId = 1001;

	[Fact]
	public void HostWorldAndItemData_RoundTripWithinTheSelectedWorld()
	{
		using var world = ItemSimWorld.Create();
		world.Host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		var store = world.Host.Services.GetRequiredService<ModWorldStateStore>();
		store.SelectEmptyWorld("world-a");
		var state = StateMod(world.Host).Context!.WorldState;

		Assert.True(state.CanWrite);
		Assert.True(state.TrySetSchemaVersion(3));
		Assert.True(state.TrySet("zone", ModValue.Text("north")));
		Assert.False(state.TryGet(null!, out var missing));
		Assert.Null(missing);
		Assert.False(state.TryRemove(null!));
		Assert.True(Kernel(world).TrySpawn(
			HostId,
			new ItemIdentity(41, "test_item"),
			ItemLocation.World(4, 8),
			new CharacterItemMsg { InstanceId = 41, ItemId = "test_item" },
			out _, out _));
		Assert.True(state.Items.TrySet(41, "quality", ModValue.Integer(7)));
		Assert.False(state.Items.TryGet(41, null!, out missing));
		Assert.Null(missing);
		Assert.False(state.Items.TryRemove(41, null!));
		Assert.False(state.Items.TrySet(0, "quality", ModValue.Integer(7)));
		Assert.False(state.Items.TrySet(999, "quality", ModValue.Integer(7)), "an id absent from the kernel is not a stable item identity");
		Assert.Equal(1, state.Count);

		var rows = store.Capture("world-a", new HashSet<ulong> { 41 });
		Assert.Contains(rows, row => row.Scope == "metadata" && row.ModSchemaVersion == 3);
		Assert.Contains(rows, row => row.Scope == "world" && row.Key == "zone");
		Assert.Contains(rows, row => row.Scope == "item" && row.ItemInstanceId == 41 && row.Key == "quality");

		store.ReplaceWorld("world-a", rows);
		Assert.Equal(3, state.SchemaVersion);
		Assert.True(state.TryGet("zone", out var zone));
		Assert.Equal(ModValue.Text("north"), zone);
		Assert.True(state.Items.TryGet(41, "quality", out var quality));
		Assert.Equal(ModValue.Integer(7), quality);

		store.SelectEmptyWorld("world-b");
		Assert.False(state.TryGet("zone", out _), "a new world starts with a different table");
		Assert.False(state.Items.TryGet(41, "quality", out _));
		Assert.Empty(store.Capture("world-a"));
	}

	[Fact]
	public void GuestAndModWithoutWritePermission_CannotReadOrChangeWorldState()
	{
		using var world = ItemSimWorld.Create();
		world.Host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		world.G1.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		world.Host.Services.GetRequiredService<ModWorldStateStore>().SelectEmptyWorld("shared-world");
		world.G1.Services.GetRequiredService<ModWorldStateStore>().SelectEmptyWorld("guest-copy");

		var hostState = StateMod(world.Host).Context!.WorldState;
		Assert.True(hostState.TrySet("host-only", ModValue.Integer(9)));

		var guestState = StateMod(world.G1).Context!.WorldState;
		Assert.False(guestState.CanWrite);
		Assert.False(guestState.TrySet("guest", ModValue.Integer(1)));
		Assert.False(guestState.TryGet("host-only", out _));

		var noPermission = EchoMod(world.Host).Context!.WorldState;
		Assert.False(noPermission.CanWrite);
		Assert.False(noPermission.TrySet("denied", ModValue.Integer(1)));
		Assert.False(noPermission.TryGet("host-only", out _));
	}

	[Fact]
	public void WorldAndItemState_EnforceSharedValueCapAndInputValidation()
	{
		using var world = ItemSimWorld.Create();
		world.Host.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		world.Host.Services.GetRequiredService<ModWorldStateStore>().SelectEmptyWorld("limited-world");
		var state = StateMod(world.Host).Context!.WorldState;

		Assert.False(state.TrySetSchemaVersion(0));
		Assert.False(state.TrySet("", ModValue.Integer(1)));
		Assert.False(state.TrySet("oversized", ModValue.Binary(new byte[32 * 1024 + 1])));
		for (var i = 0; i < 1024; i++)
		{
			Assert.True(state.TrySet($"key-{i}", ModValue.Integer(i)));
		}
		Assert.False(state.TrySet("over-cap", ModValue.Integer(1)));

		Assert.True(Kernel(world).TrySpawn(
			HostId,
			new ItemIdentity(42, "test_item"),
			ItemLocation.World(4, 8),
			new CharacterItemMsg { InstanceId = 42, ItemId = "test_item" },
			out _, out _));
		Assert.False(state.Items.TrySet(42, "also-over-cap", ModValue.Integer(1)));
	}

	private static TestStateMod StateMod(TestNode node) =>
		(TestStateMod)node.Services.GetRequiredService<ModService>().LoadedMods.Single(mod => mod is TestStateMod);

	private static TestEchoMod EchoMod(TestNode node) =>
		(TestEchoMod)node.Services.GetRequiredService<ModService>().LoadedMods.Single(mod => mod is TestEchoMod);

	private static ItemKernelAuthority Kernel(ItemSimWorld world) =>
		world.Host.Services.GetRequiredService<ItemKernelAuthority>();
}
