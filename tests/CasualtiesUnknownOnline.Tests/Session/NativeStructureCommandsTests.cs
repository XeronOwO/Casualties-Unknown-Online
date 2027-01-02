using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Session.Items;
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

[Trait("Category", "Integration")]
public sealed class NativeStructureCommandsTests
{
	private sealed class Board : IWorldCommandView
	{
		internal NetVector2 Pointer { get; set; } = new(-3.5f, -2.5f);
		public int BiomeDepth { get; set; }
		public bool DebugKeyAvailable => true;

		public bool TryRead(out WorldCoordinates grid, out NetVector2 player, out NetVector2? cursor)
		{
			grid = new WorldCoordinates(100, 100);
			player = new NetVector2(1.5f, 2.5f);
			cursor = Pointer;
			return true;
		}
	}

	private sealed class FakeStructures : INativeStructurePlacement
	{
		public IReadOnlyList<string> StructureIds { get; } =
		[
			"casualties_unknown:steelbridge",
			"casualties_unknown:woodcross",
		];

		public List<(string Id, int X, int Y)> Calls { get; } = [];
		public NativeStructurePlacementFailure FailureToReturn { get; set; }

		public bool TryResolveStructureId(string input, out string canonicalId)
		{
			var normalized = input.Contains(':') ? input : $"casualties_unknown:{input}";
			canonicalId = StructureIds.FirstOrDefault(id => id.Equals(normalized, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
			return canonicalId.Length > 0;
		}

		public bool TryPlace(string structureId, int originX, int originY, out NativeStructurePlacementFailure failure)
		{
			failure = FailureToReturn;
			if (failure != NativeStructurePlacementFailure.None)
			{
				return false;
			}

			if (!StructureIds.Contains(structureId.ToLowerInvariant()) && structureId != "steelbridge")
			{
				failure = NativeStructurePlacementFailure.UnknownStructure;
				return false;
			}

			Calls.Add((structureId, originX, originY));
			return true;
		}
	}

	private static (TestNode Host, TestNode Guest, FakeStructures HostStructures) Pair()
	{
		var rules = new MutableOptionsMonitor<HostRulesOptions>(new() { AllowMemberCheatVerbs = true });
		var (host, guest, _) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId, services =>
		{
			services.AddSingleton<Board>();
			services.AddSingleton<IWorldCommandView>(p => p.GetRequiredService<Board>());
			services.AddSingleton<FakeStructures>();
			services.Replace(ServiceDescriptor.Singleton<INativeStructurePlacement>(p => p.GetRequiredService<FakeStructures>()));
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(rules));
		});
		MarkInWorld(host);
		MarkInWorld(guest);
		WorldGenerationReports.CommitRun(host, 0);
		WorldGenerationReports.CommitRun(guest, 0);
		SeedHostEntities(host, GuestId, -3.5f, -2.5f);
		_ = host.Services.GetRequiredService<ICommandControl>();
		_ = guest.Services.GetRequiredService<ICommandControl>();
		GrantAndAnnounceCheatVerbs(host, guest);
		return (host, guest, host.Services.GetRequiredService<FakeStructures>());
	}

	[Fact]
	public void SkippingLayersDoesNotDisableStructurePlacement()
	{
		var (host, guest, structures) = Pair();
		host.Services.GetRequiredService<IWorldControl>().PublishWorldParams(
			new WorldStartParams { BiomeDepth = 7, RandomState = [1, 2, 3, 4] });
		host.Services.GetRequiredService<Board>().BiomeDepth = 7;
		Assert.True(guest.Services.GetRequiredService<ICommandControl>().TryExecute("/place structure casualties_unknown:steelbridge"));
		Assert.Single(structures.Calls);
	}

	[Fact]
	public void NativePlaceCommandHasHostRelayRoute()
	{
		var (host, _, _) = Pair();
		var command = host.Services.GetRequiredService<ConsoleCommandRegistry>().Find("place");
		Assert.NotNull(command);
		Assert.Equal("cuo", command!.RelayOwner);
		Assert.NotNull(command.RelayAnswer);
	}

	[Fact]
	public void MemberCursorIsResolvedOnTheIssuingClientAndPlacedByTheHost()
	{
		var (host, guest, structures) = Pair();

		Assert.True(guest.Services.GetRequiredService<ICommandControl>()
			.TryExecute("/place structure casualties_unknown:steelbridge"));

		Assert.True(structures.Calls.Count == 1, "host lines: " + string.Join(" | ", host.Services.GetRequiredService<ICommandControl>().Lines) + " guest lines: " + string.Join(" | ", guest.Services.GetRequiredService<ICommandControl>().Lines));
		var call = structures.Calls[0];
		Assert.Equal("casualties_unknown:steelbridge", call.Id);
		Assert.Equal(46, call.X);
		Assert.Equal(47, call.Y);
		Assert.Equal($"Placed structure 'casualties_unknown:steelbridge' at (46,47).",
			guest.Services.GetRequiredService<ICommandControl>().Lines[^1].Text);
		Assert.Equal(new PlacedNativeStructureFact("casualties_unknown:steelbridge", 46, 47, HostId),
			Assert.Single(host.Services.GetRequiredService<ItemKernelAuthority>().QueryWorldEntities()!.PlacedNativeStructures));
		Assert.Equal(new PlacedNativeStructureFact("casualties_unknown:steelbridge", 46, 47, HostId),
			Assert.Single(guest.Services.GetRequiredService<ItemKernelAuthority>().QueryWorldEntities()!.PlacedNativeStructures));
		var observer = Assert.Single(host.Services.GetRequiredService<ICommandControl>().Lines, line => line.Kind == ConsoleLineKind.Observed);
		Assert.Equal("player-2001: " + guest.Services.GetRequiredService<ICommandControl>().Lines[^1].Text, observer.Text);
	}

	[Fact]
	public void BareBuiltInIdIsAcceptedButForeignNamespaceIsRejected()
	{
		var (host, _, structures) = Pair();
		var control = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(control.TryExecute("/place structure steelbridge 2.5,3.5"));
		Assert.Equal(("casualties_unknown:steelbridge", 52, 53), structures.Calls[0]);

		Assert.True(control.TryExecute("/place structure cu:steelbridge 2.5,3.5"));
		Assert.Equal(ConsoleLineKind.Error, control.Lines[^1].Kind);
		Assert.Single(structures.Calls);
	}

	[Fact]
	public void StaleLayerViewRefusesBeforeTheHostPlacesAnything()
	{
		var (host, guest, structures) = Pair();
		host.Services.GetRequiredService<Board>().BiomeDepth = 1;

		Assert.True(guest.Services.GetRequiredService<ICommandControl>()
			.TryExecute("/place structure casualties_unknown:steelbridge"));

		Assert.Empty(structures.Calls);
		Assert.Contains("Point to a cell inside the current layer.",
			guest.Services.GetRequiredService<ICommandControl>().Lines[^1].Text);
		Assert.Single(host.Services.GetRequiredService<ICommandControl>().Lines);
	}

	[Fact]
	public void PlacementRefusalUsesLocalizedReasonWithoutLeakingEnumText()
	{
		var (_, guest, structures) = Pair();
		structures.FailureToReturn = NativeStructurePlacementFailure.Occupied;

		Assert.True(guest.Services.GetRequiredService<ICommandControl>()
			.TryExecute("/place structure casualties_unknown:steelbridge"));

		var answer = guest.Services.GetRequiredService<ICommandControl>().Lines[^1].Text;
		Assert.Contains("Structure 'casualties_unknown:steelbridge'", answer);
		Assert.Contains("would replace existing terrain", answer);
		Assert.DoesNotContain("Occupied", answer);
		Assert.Empty(structures.Calls);
	}

	[Fact]
	public void UnsupportedNativeMapTransformUsesALocalizedRefusal()
	{
		var (_, guest, structures) = Pair();
		structures.FailureToReturn = NativeStructurePlacementFailure.UnsupportedTransform;

		Assert.True(guest.Services.GetRequiredService<ICommandControl>()
			.TryExecute("/place structure casualties_unknown:steelbridge"));

		var answer = guest.Services.GetRequiredService<ICommandControl>().Lines[^1].Text;
		Assert.Contains("cannot be aligned to the world grid", answer);
		Assert.DoesNotContain("UnsupportedTransform", answer);
		Assert.Empty(structures.Calls);
	}

	[Fact]
	public void CompletionListsCanonicalStructureIds()
	{
		var (_, guest, _) = Pair();
		var suggestions = guest.Services.GetRequiredService<ICommandCompletionSource>()
			.Suggest("/place structure casualties_unknown:s");

		Assert.Contains(suggestions, suggestion => suggestion.Text == "casualties_unknown:steelbridge");
		Assert.DoesNotContain(suggestions, suggestion => suggestion.Text == "casualties_unknown:woodcross");

		var positions = guest.Services.GetRequiredService<ICommandCompletionSource>()
			.Suggest("/place structure casualties_unknown:steelbridge ");
		Assert.Contains(positions, suggestion => suggestion.Text == "cursor");
		Assert.Contains(positions, suggestion => suggestion.Text == "player");
		Assert.Contains(positions, suggestion => suggestion.Text == "random");
	}
}
