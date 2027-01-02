using CasualtiesUnknownOnline.GameState.Domains.World;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

internal static class NativeGameplayFixture
{
	internal sealed class Local(FakeWorldSummon scene) : INativeGameplay, IWorldCommandView
	{
		internal List<string> Actions { get; } = [];
		internal List<string> BlastEffects { get; } = [];
		internal bool AllowApply { get; set; } = true;

		public bool TryReplayExplosion(IReadOnlyList<string> arguments)
		{
			BlastEffects.Add(string.Join(" ", arguments));
			return true;
		}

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
		public string ModifierTitle(int index) => index == 10 ? "Solar-struck" : "Effect";
		public LayerModifierChange? PlanModifier(int index, bool enabled, ulong revision) => new(index, enabled, revision);
		internal NetVector2? Pointer { get; set; }
		public int BiomeDepth { get; set; }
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
			return AllowApply;
		}
	}

	internal static (TestNode Host, TestNode Guest, FakeNetwork Network) Pair(bool grant = true)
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

	internal static Local Port(TestNode node) => (Local)node.Services.GetRequiredService<INativeGameplay>();
	internal static ICommandControl Console(TestNode node) => node.Services.GetRequiredService<ICommandControl>();
}
