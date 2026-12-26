using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class NativeGameplayTests
{
	private sealed class Local(FakeWorldSummon scene) : INativeGameplay, IWorldCommandView
	{
		internal List<string> Actions { get; } = [];
		public bool IsItem(string name) => name is "bandage" or "plushie";
		public bool IsEntity(string name) => scene.EntityPrefabs.Contains(name) || scene.Animals.Contains(name);
		public IReadOnlyList<string> Category(string category) => category == "medical" ? ["bandage", "waterbottle"] : [];
		public IReadOnlyList<string> ArgumentWords(string name, int index) => (name, index) switch
		{
			("spawncategory", 0) => ["medical"],
			("setlimbfield", 0) => ["head"],
			("setlimbfield", 1) => ["health"],
			_ => [],
		};
		public NetVector2 CategoryDropPoint(NetVector2 center) => center;
		public int? MagazineCapacity(string prefab) => null;
		public int PlushieCount => 2;
		internal NetVector2? Pointer { get; set; }
		public int LayerIndex => 0;
		public bool DebugKeyAvailable => true;

		public bool TryRead(out WorldCoordinates grid, out NetVector2 player, out NetVector2? cursor)
		{
			grid = new WorldCoordinates(100, 80);
			player = default;
			cursor = Pointer;
			return true;
		}

		public bool TryApply(string name, IReadOnlyList<string> arguments)
		{
			Actions.Add(string.Join(" ", new[] { name }.Concat(arguments)));
			return true;
		}
	}

	private static (TestNode Host, TestNode Guest, FakeNetwork Network) Pair(bool grant = true)
	{
		var rules = new MutableOptionsMonitor<HostRulesOptions>(new() { AllowMemberCheatVerbs = true });
		var pair = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId, services =>
		{
			services.Replace(ServiceDescriptor.Singleton<IWorldSummon>(p => new FakeWorldSummon(
				p.GetRequiredService<IItemControl>(),
				p.GetRequiredService<IWorldControl>(),
				p.GetRequiredService<ISessionControl>())));
			services.AddSingleton<INativeGameplay>(p => new Local((FakeWorldSummon)p.GetRequiredService<IWorldSummon>()));
			services.AddSingleton<IWorldCommandView>(s => (Local)s.GetRequiredService<INativeGameplay>());
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules));
		});
		MarkInWorld(pair.Host);
		MarkInWorld(pair.Guest);
		WorldGenerationReports.CommitRun(pair.Host, 0);
		WorldGenerationReports.CommitRun(pair.Guest, 0);
		SeedHostEntities(pair.Host, GuestId, 5, 4);
		_ = Console(pair.Host);
		_ = Console(pair.Guest);
		if (grant)
		{
			GrantAndAnnounceCheatVerbs(pair.Host, pair.Guest);
		}

		return pair;
	}

	private static Local Port(TestNode node) => (Local)node.Services.GetRequiredService<INativeGameplay>();
	private static ICommandControl Console(TestNode node) => node.Services.GetRequiredService<ICommandControl>();

	[Fact]
	public void NativeUtilityRepliesUseTheSamePlayerButTheFirstCheatWarningIsASystemNotice()
	{
		var (_, guest, _) = Pair();
		var native = new NativeConsoleInput();
		native.Bind(Console(guest));
		Assert.Equal($"player-{GuestId}: a local log", native.FormatNativeReply("a local log"));
		native.ShowAchievementWarning();
		var warning = Console(guest).Lines[^1];
		Assert.Equal(ConsoleLineKind.Info, warning.Kind);
		Assert.Equal("cheat.achievements_disabled", warning.Key);
		Assert.Null(warning.Issuer);
	}

	[Fact]
	public void EveryNativeRuntimeCommandHasAnExplicitSessionRoute()
	{
		var (host, _, _) = Pair();
		var console = (CommandConsoleService)Console(host);
		var native = new NativeConsoleInput();
		native.Bind(console);
		var root = new DirectoryInfo(AppContext.BaseDirectory);
		while (root is not null && !File.Exists(Path.Combine(root.FullName, "CasualtiesUnknownOnline.slnx")))
		{
			root = root.Parent;
		}

		var census = File.ReadAllText(Path.Combine(root!.FullName, "docs", "design", "mechanics", "console.md"));
		var rows = Regex.Matches(census, @"^\| `([a-z0-9]+)` \(ConsoleScript.cs:.*$", RegexOptions.Multiline);
		Assert.Equal(48, rows.Select(row => row.Groups[1].Value).Distinct().Count());
		foreach (Match row in rows)
		{
			var name = row.Groups[1].Value;
			var local = native.ShouldRunNativeLocalCommand(name, false);
			if (name == "dunemode")
			{
				Assert.Contains("Unavailable online", row.Value, StringComparison.Ordinal);
				Assert.False(local || console.OwnsCommandName(name), name);
				continue;
			}

			Assert.True(local ^ console.OwnsCommandName(name), name);
			Assert.DoesNotContain("Unknown-command", row.Value);
			Assert.Equal(local, row.Value.Contains("Native local", StringComparison.Ordinal));
		}
	}

	[Theory]
	[InlineData("coagulate")]
	[InlineData("amputate head")]
	[InlineData("reattach leftarm")]
	[InlineData("resetskills")]
	[InlineData("addxp str 25")]
	[InlineData("setbodyfield thirst 5")]
	[InlineData("setlimbfield head health 12")]
	[InlineData("addliquid water 30")]
	[InlineData("starterkit")]
	[InlineData("talk two words")]
	[InlineData("locate wall 1")]
	[InlineData("fullbright")]
	public void ImplicitOwnerIsTheGuestEvenThroughANativeBind(string command)
	{
		var (host, guest, _) = Pair();
		var native = new NativeConsoleInput();
		native.Bind(Console(guest));
		Assert.True(native.Execute(command.Split(' ')));
		Assert.Equal([command], Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
		Assert.StartsWith($"player-{GuestId}: ", Console(guest).Lines[^1].Text);
	}

	[Fact]
	public void SelectorsAndAliasesUseOnePermissionAndOneIssuer()
	{
		var (host, guest, _) = Pair();
		Assert.True(Console(guest).TryExecute($"/xp player-{HostId} str 10"));
		Assert.Equal(["addxp str 10"], Port(host).Actions);
		Assert.Equal($"player-{GuestId}: Applied /addxp to player-{HostId}.", Console(guest).Lines[^1].Text);
		Assert.True(Console(host).TryExecute("/coagulate @a"));
		Assert.Equal(["addxp str 10", "coagulate"], Port(host).Actions);
		Assert.Equal(["coagulate"], Port(guest).Actions);
		Assert.False(Console(guest).TryExecute("/saveandquit"));
		Assert.True(Console(host).TryExecute("/nukeplayerprefs"));
		Assert.Equal(2, Port(host).Actions.Count);
	}

	[Theory]
	[InlineData("dunemode", true)]
	[InlineData("DuneMode", false)]
	public void RetiredCommandsCannotRunOrAdvertiseThemselvesOnline(string name, bool grant)
	{
		var (host, guest, _) = Pair(grant);
		foreach (var peer in new[] { host, guest })
		{
			var console = (CommandConsoleService)Console(peer);
			var native = new NativeConsoleInput();
			native.Bind(console);
			Assert.False(console.TryExecute("/" + name));
			Assert.Equal("console.command.unknown", console.Lines[^1].Key);
			Assert.False(native.ShouldRunNativeLocalCommand(name, false));
			Assert.False(native.ShouldRunNativeLocalCommand(name, true));
			Assert.False(native.Execute([name]));
			Assert.Equal("console.command.unknown", console.Lines[^1].Key);
			Assert.DoesNotContain(console.Commands, command => command.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
			Assert.DoesNotContain(console.Suggest("/" + name[..4]), row => row.Text.Equals(name, StringComparison.OrdinalIgnoreCase));
			Assert.DoesNotContain(console.Suggest("/help " + name[..4]), row => row.Text.Equals(name, StringComparison.OrdinalIgnoreCase));
			Assert.True(console.TryExecute("/help " + name));
			Assert.Equal("console.command.unknown", console.Lines[^1].Key);
			Assert.False(NativeGameplayPolicy.ValidInstruction(name.ToLowerInvariant(), []));
			Assert.Empty(Port(peer).Actions);
		}
	}

	[Fact]
	public void DestructiveLocalActionRequiresConfirmationAndCannotBeSentToAnotherPlayer()
	{
		// Only the in-memory recording port is installed. No game preferences are accessed.
		var (host, guest, _) = Pair();
		foreach (var line in new[] { "/nukeplayerprefs", "/nukeplayerprefs *", "/nukeplayerprefs key", "/nukeplayerprefs @a key --confirm" })
		{
			Assert.True(Console(guest).TryExecute(line));
			Assert.Equal("native.confirm_preferences", Console(guest).Lines[^1].Key);
		}

		Assert.Empty(Port(guest).Actions);
		Assert.True(Console(guest).TryExecute("/nukeplayerprefs key --confirm"));
		Assert.True(Console(guest).TryExecute("/nukeplayerprefs * --confirm"));
		Assert.Equal(["nukeplayerprefs key", "nukeplayerprefs"], Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
		Assert.False(NativeGameplayPolicy.ValidInstruction("nukeplayerprefs", []));
		Assert.False(NativeGameplayPolicy.ValidInstruction("nukeplayerprefs", ["key"]));
	}

	[Fact]
	public void UngrantedSpeakerCannotChangeAnybodyElsesState()
	{
		var (host, guest, _) = Pair(grant: false);
		foreach (var line in new[] { "/xp @a int 1", "/coagulate", "/talk @a message", "/nukeplayerprefs * --confirm", "/explode 0,1" })
		{
			Assert.Equal(line.StartsWith("/talk", StringComparison.Ordinal), Console(guest).TryExecute(line));
			Assert.Equal(ConsoleLineKind.Error, Console(guest).Lines[^1].Kind);
		}

		Assert.True(Console(guest).TryExecute("/talk greetings"));
		Assert.Equal(["talk greetings"], Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
	}

	[Theory]
	[InlineData("/spawncategory med", "medical")]
	[InlineData("/spawncategory medical cu", "cursor")]
	[InlineData("/spawn bandage r", "random")]
	[InlineData("/spawn casualties_unknown:bandage r", "random")]
	[InlineData("/spawn beartrap cu", "cursor")]
	[InlineData("/summon entity beartrap pl", "player")]
	[InlineData("/explode p", "player")]
	[InlineData("/xp st", "str")]
	[InlineData("/experience @s re", "res")]
	[InlineData("/addxp @", "@a")]
	[InlineData("/timescale 2", "20")]
	[InlineData("/spawncharacter ", "2")]
	[InlineData("/setlimbfield head h", "health")]
	[InlineData("/setlimbfield @s head h", "health")]
	public void NativeArgumentsCompleteInTheirOwnSlot(string line, string word)
	{
		var (_, guest, _) = Pair();
		var source = (CommandConsoleService)Console(guest);
		Assert.Contains(source.Suggest(line), match => match.Text == word);
	}

	[Fact]
	public void CategoriesUseTheMemberPointerAndTheUsualLooseItemPath()
	{
		var (host, guest, _) = Pair();
		Port(guest).Pointer = new(12f, 19f);
		Assert.True(Console(guest).TryExecute("/spawncategory medical"));
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		Assert.Equal([("bandage", WorldSummonKind.Item, ""), ("waterbottle", WorldSummonKind.Item, "")], scene.Attempts);
		Assert.Equal(2, scene.CreatedItems.Count);
		foreach (var peer in new[] { host, guest })
		{
			var loose = peer.Services.GetRequiredService<ItemService>().GetWorldItemsForDiagnostics();
			Assert.Equal(2, loose.Select(row => row.ItemId).Distinct().Count());
			Assert.All(loose, row => Assert.Equal(new NetVector2(12f, 19f), row.Pos));
		}
		Assert.Empty(Port(guest).Actions);
		Assert.True(Console(guest).TryExecute("/spawncategory missing"));
		Assert.Equal(ConsoleLineKind.Error, Console(guest).Lines[^1].Kind);
		Assert.Equal(2, scene.Attempts.Count);
	}

	[Fact]
	public void LooseSpawnsUseTypedItemState()
	{
		var (host, guest, _) = Pair();
		Port(guest).Pointer = new(12f, 19f);
		Assert.True(Console(guest).TryExecute("/spawn bandage cursor 0.5 2"));
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		Assert.Equal(2, scene.CreatedItems.Count);
		Assert.All(scene.CreatedItems, item => Assert.Equal(0.5f, item.Condition));
		Assert.True(Console(guest).TryExecute("/plushies"));
		var plush = scene.Attempts[^1];
		Assert.Equal("plushie", plush.PrefabId);
		Assert.Contains("PlushScript", plush.State);
	}

	[Theory]
	[InlineData("bandage", true)]
	[InlineData("casualties_unknown:bandage", false)]
	public void AmbiguousSpawnHasNoSideEffectsAndSummonChoosesTheRequestedKind(string id, bool member)
	{
		var (host, guest, _) = Pair();
		var issuer = member ? guest : host;
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		scene.EntityPrefabs.Add("bandage");
		Assert.True(Console(issuer).TryExecute($"/spawn {id} player 1 2"));
		var refusal = Console(issuer).Lines[^1];
		Assert.Equal(ConsoleLineKind.Error, refusal.Kind);
		Assert.Contains("/summon item " + id, refusal.Text);
		Assert.Contains("/summon entity " + id, refusal.Text);
		Assert.Empty(scene.Attempts);
		Assert.Empty(scene.CreatedItems);
		Assert.Empty(host.Services.GetRequiredService<ItemService>().GetWorldItemsForDiagnostics());

		Assert.True(Console(issuer).TryExecute($"/summon entity {id} player"));
		Assert.Equal(("bandage", WorldSummonKind.Entity, ""), Assert.Single(scene.Attempts));
		Assert.Empty(scene.CreatedItems);
		Assert.True(Console(issuer).TryExecute($"/summon item {id} player {{Condition:0.5f}}"));
		Assert.Equal(0.5f, Assert.Single(scene.CreatedItems).Condition);
		Assert.Equal(2, scene.Attempts.Count);
	}

	[Fact]
	public void NativeSpawnTakesEitherKindInTheSameSlotAndOnlyAppliesConditionToItems()
	{
		var (host, guest, _) = Pair();
		Port(guest).Pointer = new(12f, 19f);
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		Assert.True(Console(guest).TryExecute("/spawn casualties_unknown:beartrap cursor 0.4 2"));
		Assert.Equal(2, scene.Attempts.Count);
		Assert.All(scene.Attempts, call => Assert.Equal(("beartrap", WorldSummonKind.Entity, ""), call));
		Assert.True(Console(guest).TryExecute("/spawn medcrate"));
		Assert.Equal("medcrate", scene.Attempts[^1].PrefabId);
		Assert.True(Console(guest).TryExecute("/spawn casualties_unknown:bandage cursor 0.4 2"));
		Assert.Equal(2, scene.CreatedItems.Count);
		Assert.All(scene.CreatedItems, item => Assert.Equal(0.4f, item.Condition));
		Assert.True(Console(host).TryExecute("/spawn casualties_unknown:medcrate 12,19"));
		Assert.Equal(("medcrate", WorldSummonKind.Entity, ""), scene.Attempts[^1]);
	}

	[Theory]
	[InlineData("/spawn beartrap player 1 0")]
	[InlineData("/spawn beartrap player 1 129")]
	[InlineData("/spawn beartrap player 2")]
	[InlineData("/spawn missing:beartrap player")]
	[InlineData("/spawn item beartrap player")]
	[InlineData("/spawn entity bandage player")]
	[InlineData("/spawn missing:bandage player")]
	[InlineData("/spawn beartrap player 1 1 extra")]
	public void InvalidSpawnArgumentsNeverCreateOrGiveAnything(string line)
	{
		var (host, guest, _) = Pair();
		Assert.True(Console(guest).TryExecute(line));
		Assert.Equal(ConsoleLineKind.Error, Console(guest).Lines[^1].Kind);
		var scene = (FakeWorldSummon)host.Services.GetRequiredService<IWorldSummon>();
		Assert.Empty(scene.CreatedItems);
		Assert.Empty(scene.Attempts);
	}

	[Fact]
	public void TimeScaleObeysTheManualSpeedRuleEvenForTheHost()
	{
		var (host, guest, _) = Pair();
		foreach (var node in new[] { host, guest })
		{
			Assert.True(Console(node).TryExecute("/timescale 5"));
			Assert.Equal("native.speed", Console(node).Lines[^1].Key);
			Assert.Empty(Port(node).Actions);
		}
	}

	[Fact]
	public void GuestPointerIsResolvedBeforeSharedEditsAndOwnerInstructions()
	{
		var (host, guest, _) = Pair();
		Port(guest).Pointer = new(2.25f, -5f);
		Assert.True(Console(guest).TryExecute("/explode cursor 1-2"));
		Assert.True(Console(guest).TryExecute("/floodfill cursor 4"));
		Assert.True(Console(guest).TryExecute("/spawncharacter 2 cursor"));
		Assert.True(Console(guest).TryExecute("/applylayermodifier 1"));
		Assert.Equal(["explode 2.25,-5.0 1-2", "floodfill 2.25,-5.0 4", "spawncharacter 2 2.25,-5.0", "applylayermodifier 1"], Port(host).Actions);
		Assert.Equal(["spawncharacter 2 2.25,-5.0", "applylayermodifier 1"], Port(guest).Actions);
	}

	[Fact]
	public void OnlyRecognizedActionsFromTheCurrentHostAndGenerationCanReachOwners()
	{
		var (host, guest, network) = Pair();
		var msg = new GameplayInstructionMsg { Name = "coagulate", Generation = WorldGenerationReports.StampOf(host, layerOverride: 3), Issuer = HostId };
		void Deliver() => network.Deliver(HostId, GuestId, NetPacket.Encode(NetMsg.GameplayInstruction, msg));
		Deliver();
		msg.Generation = WorldGenerationReports.StampOf(host);
		network.Deliver(GuestId, HostId, NetPacket.Encode(NetMsg.GameplayInstruction, msg));
		msg.Name = "saveandquit";
		Deliver();
		msg.Name = "addxp";
		msg.Arguments = ["int", "NaN"];
		Deliver();
		msg.Arguments = ["int", "5"];
		msg.Issuer = 0;
		Deliver();
		Assert.Empty(Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
		msg.Issuer = HostId;
		Deliver();
		Assert.Equal(["addxp int 5"], Port(guest).Actions);
	}
}
