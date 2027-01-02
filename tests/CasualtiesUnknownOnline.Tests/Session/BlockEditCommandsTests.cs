using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class BlockEditCommandsTests
{
	private sealed class Board : ICommandBlockAccess, IWorldCommandView
	{
		internal readonly Dictionary<(int, int, bool), ushort> Cells = [];
		public int BiomeDepth { get; set; }
		public bool DebugKeyAvailable => true;
		internal NetVector2 Pointer { get; set; } = new(-3.5f, -2.5f);
		public IReadOnlyList<ResourceLocationEntry> Entries { get; } =
		[
			new(ContentId.Parse("casualties_unknown:air"), ModContentKind.Tile, "Air"),
			new(ContentId.Parse("casualties_unknown:glass"), ModContentKind.Tile, "Glass"),
			new(ContentId.Parse("paint:glass"), ModContentKind.Tile, "Tinted glass"),
		];

		public bool TryResolve(ContentId id, out ushort block)
		{
			block = id.ToString() switch
			{
				"casualties_unknown:air" => 0,
				"casualties_unknown:glass" => 7,
				"paint:glass" => 43,
				_ => ushort.MaxValue,
			};
			return block != ushort.MaxValue;
		}

		public bool TryRead(out WorldCoordinates grid, out NetVector2 player, out NetVector2? cursor)
		{
			grid = new WorldCoordinates(100, 100);
			player = new NetVector2(0.25f, 0.25f);
			cursor = Pointer;
			return true;
		}

		public ushort Read(int x, int y, bool background) => Cells.GetValueOrDefault((x, y, background));

		public void Write(DamagedBlock cell) => Cells[(cell.X, cell.Y, cell.Background)] = cell.Block;
	}

	private static (TestNode Host, TestNode Guest) Pair(bool grant = true)
	{
		var rules = new MutableOptionsMonitor<HostRulesOptions>(new() { AllowMemberCheatVerbs = true });
		var pair = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId, services =>
		{
			services.AddSingleton<Board>();
			services.AddSingleton<IWorldCommandView>(s => s.GetRequiredService<Board>());
			services.AddSingleton<ICommandBlockAccess>(s => s.GetRequiredService<Board>());
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules));
		});
		MarkInWorld(pair.Host);
		MarkInWorld(pair.Guest);
		WorldGenerationReports.CommitRun(pair.Host, 0);
		WorldGenerationReports.CommitRun(pair.Guest, 0);
		SeedHostEntities(pair.Host, GuestId, 5, 4);
		_ = Control(pair.Host);
		_ = Control(pair.Guest);
		if (grant)
		{
			GrantAndAnnounceCheatVerbs(pair.Host, pair.Guest);
		}

		return (pair.Host, pair.Guest);
	}

	private static Board Map(TestNode node) => node.Services.GetRequiredService<Board>();
	private static ICommandControl Control(TestNode node) => node.Services.GetRequiredService<ICommandControl>();

	[Theory]
	[InlineData("-2 -1 0 1")]
	[InlineData("0 1 -2 -1")]
	public void OppositeCornersReachBothPeersWithoutTouchingTheOtherPlane(string corners)
	{
		var (host, guest) = Pair();
		var received = new List<DamagedBlock>();
		guest.Services.GetRequiredService<IWorldControl>().BlockStateReceived += rows => received.AddRange(rows);
		Assert.True(Control(guest).TryExecute($"/fillbg {corners} paint:glass"));
		Assert.Equal(9, received.Count);
		var answer = Control(guest).Lines[^1];
		Assert.Equal("edit.changed", answer.Key);
		Assert.Equal(["fillbg", "9"], answer.Args);
		Assert.Equal($"Changed 9 cells with /fillbg.", answer.Text);
		Assert.All(received, cell => Assert.True(cell.Background && cell.Block == 43));
		Assert.Equal(43, Map(host).Read(48, 49, true));
		Assert.Equal(43, Map(host).Read(50, 51, true));
		Assert.Empty(Map(guest).Cells);
		Assert.True(Control(host).TryExecute("/setblock -2 -1 casualties_unknown:glass"));
		Assert.True(Control(host).TryExecute("/setblockbg -2 -1 casualties_unknown:air"));
		Assert.Equal(7, Map(host).Read(48, 49, false));
		Assert.Equal(0, Map(host).Read(48, 49, true));
		Assert.Equal(11, received.Count);
		Assert.Equal(0, received[^1].Block);
	}

	[Theory]
	[InlineData("glass")]
	[InlineData("CASUALTIES_UNKNOWN:Glass")]
	public void BareAndQualifiedBlockNamesSelectTheSameBuiltInTile(string name)
	{
		var (host, guest) = Pair();
		Control(guest).TryExecute($"/setblock ~ ~ {name}");
		Assert.Equal(7, Map(host).Read(55, 54, false));
	}

	[Fact]
	public void ABlockEditUsesTheGeneratedMapAfterSkippingLayers()
	{
		var (host, guest) = Pair();
		host.Services.GetRequiredService<IWorldControl>().PublishWorldParams(
			new WorldStartParams { BiomeDepth = 7, RandomState = [1, 2, 3, 4] });
		Map(host).BiomeDepth = 7;
		Assert.True(Control(guest).TryExecute("/setblock 0 0 casualties_unknown:glass"));
		Assert.Equal("edit.changed", Control(guest).Lines[^1].Key);
	}

	[Fact]
	public void OverlappingCloneReadsAllSourceCellsBeforeWritingAndUsesTheIssuersOrigin()
	{
		var (host, guest) = Pair();
		Control(guest).TryExecute("/setblock ~ ~ casualties_unknown:glass");
		Control(guest).TryExecute("/setblock ~1 ~ paint:glass");
		Control(guest).TryExecute("/clone ~ ~ ~1 ~ ~1 ~");
		Assert.Equal(7, Map(host).Read(55, 54, false));
		Assert.Equal(7, Map(host).Read(56, 54, false));
		Assert.Equal(43, Map(host).Read(57, 54, false));
	}

	[Theory]
	[InlineData("/fill 0 0 50 0 casualties_unknown:glass")]
	[InlineData("/fill 0 0 -51 0 casualties_unknown:glass")]
	[InlineData("/fill -50 -50 49 49 casualties_unknown:glass")]
	[InlineData("/setblock 1 2 other:glass")]
	[InlineData("/setblock 1 2 cu:glass")]
	[InlineData("/setblock NaN 1 casualties_unknown:glass")]
	[InlineData("/clonebg 0 0 1 1 49 49")]
	[InlineData("/fillbg 1 2 3 casualties_unknown:glass")]
	public void InvalidPlansNeverPartiallyApply(string input)
	{
		var (host, _) = Pair();
		Control(host).TryExecute(input);
		Assert.Equal(ConsoleLineKind.Error, Control(host).Lines[^1].Kind);
		Assert.Empty(Map(host).Cells);
	}

	[Fact]
	public void PermissionAndLayerMismatchRejectWritesBeforeMutation()
	{
		var (host, guest) = Pair(false);
		Control(guest).TryExecute("/setblock 0 0 casualties_unknown:glass");
		Assert.Equal(ConsoleLineKind.Error, Control(guest).Lines[^1].Kind);
		Map(host).BiomeDepth++;
		Control(host).TryExecute("/setblockbg 0 0 casualties_unknown:glass");
		Assert.Equal(ConsoleLineKind.Error, Control(host).Lines[^1].Kind);
		Assert.Empty(Map(host).Cells);
	}

	[Fact]
	public void EachTabCommitsOnePairAndOnlyTheRemainingTileSlotOffersIds()
	{
		var (_, guest) = Pair();
		var editor = guest.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		editor.SetInput("/fill ");
		Assert.True(editor.CycleCompletion());
		Assert.Equal("/fill -4 -3", editor.Input);
		editor.InsertText(" ");
		Map(guest).Pointer = new NetVector2(1.75f, 4.12f);
		Assert.True(editor.CycleCompletion());
		Assert.Equal("/fill -4 -3 1 4", editor.Input);
		editor.InsertText(" paint:");
		Assert.True(editor.CycleCompletion());
		Assert.Equal("/fill -4 -3 1 4 paint:glass", editor.Input);
	}

	[Theory]
	[InlineData("", false)]
	[InlineData("bg", true)]
	public void BlockModesRespectAirAndProtectTheOtherPlane(string suffix, bool background)
	{
		var (host, guest) = Pair();
		var board = Map(host);
		var console = Control(guest);
		Assert.True(console.TryExecute($"/setblock{suffix} 0 0 paint:glass"));
		Assert.True(console.TryExecute($"/setblock{suffix} 0 0 glass keep"));
		Assert.Equal(43, board.Read(50, 50, background));
		Assert.True(console.TryExecute($"/fill{suffix} -1 -1 1 1 glass outline"));
		Assert.Equal(43, board.Read(50, 50, background));
		Assert.Equal(7, board.Read(49, 49, background));
		Assert.True(console.TryExecute($"/fill{suffix} -1 -1 1 1 glass hollow"));
		Assert.Equal(0, board.Read(50, 50, background));
		Assert.True(console.TryExecute($"/fill{suffix} 3 -1 5 1 paint:glass keep"));
		Assert.True(console.TryExecute($"/clone{suffix} -1 -1 1 1 3 -1 masked"));
		Assert.Equal(43, board.Read(54, 50, background));
		Assert.Equal(7, board.Read(53, 49, background));
		Assert.All(board.Cells.Keys, key => Assert.Equal(background, key.Item3));
		var editor = guest.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		editor.SetInput($"/fill{suffix} -1 -1 1 1 glass ho");
		Assert.True(editor.CycleCompletion());
		Assert.EndsWith(" glass hollow", editor.Input);
	}

	[Fact]
	public void BothPlanesSurviveCaptureRestoreJoinAndReconciliationAtOneCoordinate()
	{
		var (host, guest) = Pair();
		var control = host.Services.GetRequiredService<IWorldControl>();
		var facts = host.Services.GetRequiredService<IWorldFactSource>();
		control.ReportBlockState(3, 8, 20);
		control.PublishBlockEdit([new DamagedBlock(3, 8, 7, Background: true)]);
		var cut = facts.CaptureBlockStates();
		Assert.Equal(2, cut.Count);
		facts.ApplyFacts(cut, null, 1);
		var received = new List<DamagedBlock>();
		guest.Services.GetRequiredService<IWorldControl>().BlockStateReceived += rows => received.AddRange(rows);
		control.SendBlockStateSnapshot(GuestId);
		Assert.Equal(20, received.Single(r => !r.Background).Block);
		Assert.Equal(7, received.Single(r => r.Background).Block);
		var repair = new BlockTableReconciler();
		Assert.Equal(2, Assert.Single(repair.Diff([GuestId], received)).Rows.Count);
		Assert.Empty(repair.Diff([GuestId], received));
		control.RemoveBlockState(3, 8);
		Assert.True(Assert.Single(facts.CaptureBlockStates()).Background);
	}
}
