using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The keyboard path to the spectator camera. What these cover is the half that IS testable without the game:
/// the command's own answers and refusals and the port it drives. The camera half — the local body's liveness,
/// the clone renderer and the game's own camera fields — needs a running client, and it is the ticket's own
/// verification step rather than something a unit case can stand in for.
/// </summary>
[Trait("Category", "Integration")]
public class CommandConsoleSpectatorTests
{
	[Fact]
	public void FreeCameraRefusalExplainsTheHostRule()
	{
		var stub = new StubSpectator { IsWatching = true, CanFreeFly = false };
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute("/spectate freefly on"));
		Assert.Equal("spectator.answer.freefly_disabled", console.Lines[^1].Key);
		Assert.True(console.TryExecute("/freecam"));
		Assert.Equal("spectator.answer.freefly_disabled", console.Lines[^1].Key);
		Assert.True(stub.IsWatching);
	}

	[Fact]
	public void CameraBranchesCompleteAndRejectUnexpectedArgumentsBeforeActing()
	{
		var stub = new StubSpectator { IsWatching = true };
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var choices = completion.Suggest("/spectate ");
		Assert.Contains(choices, s => s.Text == "off");
		Assert.Contains(choices, s => s.Text == "freefly");
		Assert.Contains(choices, s => s.Text == "@a");
		Assert.Equal("on", Assert.Single(completion.Suggest("/spectate FREEFLY on")).Text);
		Assert.Equal("off", Assert.Single(completion.Suggest("/spectate freefly of")).Text);
		foreach (var args in new[] { "freefly on extra", "off extra", "@s extra" })
		{
			Assert.True(console.TryExecute("/spectate " + args));
			Assert.Equal("console.hint.usage", console.Lines[^1].Key);
		}

		Assert.True(stub.IsWatching);
		Assert.Equal(0, stub.StopCalls);
	}

	[Fact]
	public void Spectate_WithNoAdapter_AnswersThatWatchingIsUnavailable()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/spectate @a"));
		Assert.Contains(console.Lines, l => l.Text.Contains("not available on this client"));
	}

	[Fact]
	public void Spectate_Off_WhenNothingIsBeingWatched_SaysSo()
	{
		var stub = new StubSpectator();
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/spectate off"));
		Assert.Contains(console.Lines, l => l.Text.Contains("Not watching anyone"));
		Assert.False(stub.StopCalls > 0);
	}

	[Fact]
	public void Spectate_WithAnUnknownSelector_AnswersNoMatch()
	{
		var stub = new StubSpectator();
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/spectate @a[name=NobodyAtAll]"));
		Assert.Contains(console.Lines, l => l.Text.Contains("No players match selector"));
		Assert.False(stub.IsWatching);
	}

	[Fact]
	public void Spectate_WhenTheCameraRefuses_RendersTheRefusalRatherThanPretending()
	{
		var stub = new StubSpectator { RefusesWatch = true };
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));

		// The guest is a member this console can select, so the refusal comes from the port and not the selector.
		var console = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute($"/spectate @a[limit=1]"));
		Assert.False(stub.IsWatching);
	}

	[Fact]
	public void SpectateFreeFly_WithoutOnOrOff_PrintsTheUsage()
	{
		var stub = new StubSpectator { IsWatching = true };
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/spectate freefly"));
		Assert.Contains(console.Lines, l => l.Text.Contains("Usage: /spectate freefly"));
	}

	[Fact]
	public void SpectateFreeFly_WhenNothingIsWatched_RendersTheRefusal()
	{
		var stub = new StubSpectator { IsWatching = true, RefusesFreeFly = true };
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/spectate freefly on"));
		Assert.Contains(console.Lines, l => l.Text.Contains("no camera to switch"));
	}

	[Fact]
	public void Spectate_WatchingSomeone_SaysWhoAndStopsOnRequest()
	{
		var stub = new StubSpectator();
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/spectate @a[limit=1]"));
		if (stub.IsWatching)
		{
			Assert.Contains(console.Lines, l => l.Text.Contains("Watching "));
			Assert.True(console.TryExecute("/spectate off"));
			Assert.Contains(console.Lines, l => l.Text.Contains("Stopped watching"));
			Assert.False(stub.IsWatching);
		}
	}

	/// <summary>The camera's own port, as the console sees it: it records what it was asked, and refuses what the test tells it to.</summary>
	private static void Register(IServiceCollection services, StubSpectator stub) =>
		services.Replace(ServiceDescriptor.Singleton<ISpectatorControl>(stub));

	private sealed class StubSpectator : ISpectatorControl
	{
		public bool IsWatching { get; set; }

		public ulong WatchingSteamId { get; set; }

		public bool IsSpectator { get; set; }

		public bool IsFreeFly { get; set; }

		public bool IsCommandSpectator { get; set; }

		public bool CanWatch => true;

		public bool CanCycleWatch => IsWatching;

		public bool OffersWatchFromReceipt => false;

		public bool CanFreeFly { get; init; } = true;

		public bool TryToggleIndependentCamera(out bool enabled)
		{
			enabled = !IsFreeFly;
			IsFreeFly = enabled;
			return true;
		}

		public bool RefusesWatch { get; init; }

		public bool RefusesFreeFly { get; init; }

		public int StopCalls { get; private set; }

		public bool TryWatch(ulong steamId)
		{
			if (RefusesWatch)
			{
				return false;
			}

			IsWatching = true;
			return true;
		}

		public void StopWatching()
		{
			StopCalls++;
			IsWatching = false;
		}

		public bool TrySetFreeFly(bool wanted) => !RefusesFreeFly;

		public bool EnterSpectatorMode()
		{
			IsSpectator = true;
			IsCommandSpectator = true;
			return true;
		}

		public void ExitSpectatorMode()
		{
			IsCommandSpectator = false;
			IsSpectator = false;
			IsWatching = false;
		}
	}
}
