using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Permissions;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The mode switch's half that needs no game process: the command's own answers and the port it drives. The mode
/// itself — the camera, the suppression and the possessed HUD — needs a running client and is the ticket's
/// acceptance, not something a unit case can stand in for.
/// </summary>
[Trait("Category", "Integration")]
public class CommandConsoleGamemodeTests
{
	[Fact]
	public void IndependentCameraNeedsCheats()
	{
		var stub = new StubSpectator();
		var (host, guest) = ChineseSession(stub);
		var player = guest.Services.GetRequiredService<ICommandControl>();
		Assert.True(player.TryExecute("/freecam"));
		Assert.Equal(ConsoleLineKind.Error, player.Lines[^1].Kind);
		Assert.False(stub.IsFreeFly);
		var admin = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(admin.TryExecute("/freecam"));
		Assert.True(stub.IsFreeFly);
		Assert.True(admin.TryExecute("/freecam"));
		Assert.False(stub.IsFreeFly);
	}

	[Fact]
	public void ExplicitSpectatorCanTakeOverAnOrdinaryWatch()
	{
		var stub = new StubSpectator { IsSpectator = true, IsWatching = true };
		var (host, _) = ChineseSession(stub);
		var console = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute("/gamemode spectator"));
		Assert.True(stub.IsCommandSpectator);
		Assert.True(stub.IsWatching);
		Assert.True(console.TryExecute("/gamemode survivor"));
		Assert.False(stub.IsCommandSpectator);
		Assert.False(stub.IsWatching);
	}

	[Fact]
	public void Gamemode_WithNoAdapter_AnswersThatTheModeIsUnavailable()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/gamemode spectator"));
		Assert.Contains(console.Lines, l => l.Text.Contains("not available on this client"));
	}

	[Fact]
	public void Gamemode_RefusalAndSuccess_CarryTheirOwnKinds()
	{
		// The ticket's acceptance bar: a refusal must be readable as one, not only by its words. The unknown mode is
		// the refusal; the successful switch that follows is the success, and both are asserted by KIND.
		var stub = new StubSpectator();
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/gamemode nonsense"));
		Assert.Contains(console.Lines, l => l.Kind == ConsoleLineKind.Error && l.Text.Contains("Unknown mode"));

		Assert.True(console.TryExecute("/gamemode spectator"));
		Assert.Contains(console.Lines, l => l.Kind == ConsoleLineKind.Success && l.Text.Contains("Spectator mode on"));
	}

	[Fact]
	public void Gamemode_Spectator_EntersTheModeAndSaysHowToWatch()
	{
		var stub = new StubSpectator();
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/gamemode spectator"));
		Assert.True(stub.IsSpectator);
		Assert.Contains(console.Lines, l => l.Text.Contains("Spectator mode on"));
	}

	[Fact]
	public void Gamemode_Survivor_LeavesTheMode()
	{
		var stub = new StubSpectator { IsSpectator = true };
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/gamemode survivor"));
		Assert.False(stub.IsSpectator);
		Assert.Equal(1, stub.ExitCalls);
		Assert.Contains(console.Lines, l => l.Text.Contains("Normal play."));
	}

	[Fact]
	public void Gamemode_WhenTheModeRefuses_SaysWhyInsteadOfPretending()
	{
		var stub = new StubSpectator { RefusesEnter = true };
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/gamemode spectator"));
		Assert.False(stub.IsSpectator);
		Assert.Contains(console.Lines, l => l.Text.Contains("unavailable here"));
	}

	[Fact]
	public void Gamemode_WithNoArgument_PrintsTheUsageAndTheCurrentMode()
	{
		var stub = new StubSpectator();
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/gamemode"));
		Assert.Contains(console.Lines, l => l.Text.Contains("Usage: /gamemode survivor|spectator (currently survivor)"));
	}

	[Fact]
	public void Gamemode_WithAnUnknownMode_NamesTheUsage()
	{
		var stub = new StubSpectator();
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId, extraRegistrations: services => Register(services, stub));
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/gamemode creative"));
		Assert.Contains(console.Lines, l => l.Text.Contains("Unknown mode 'creative'"));
	}

	[Fact]
	public void ChineseGuest_RequiresGrantToEnter_ButCanLeaveAfterRevoke()
	{
		var stub = new StubSpectator();
		var (host, guest) = ChineseSession(stub);
		var admin = host.Services.GetRequiredService<ICommandControl>();
		var player = guest.Services.GetRequiredService<ICommandControl>();
		Assert.False(player.TryExecute($"/op {GuestId}"));
		Assert.Contains("仅主机", player.Lines[^1].Text);
		Assert.True(player.TryExecute("/gamemode spectator"));
		Assert.Equal(ConsoleLineKind.Error, player.Lines[^1].Kind);
		Assert.Contains("/op", player.Lines[^1].Text);
		Assert.False(stub.IsSpectator);

		Assert.True(admin.TryExecute($"/op {GuestId}"));
		Assert.Contains($"已授予 player-{GuestId}", admin.Lines[^1].Text);
		Assert.True(admin.TryExecute($"/op {GuestId}"));
		Assert.Contains("重新同步", admin.Lines[^1].Text);
		Assert.True(player.TryExecute("/gamemode spectator"));
		Assert.Equal(ConsoleLineKind.Success, player.Lines[^1].Kind);
		Assert.Contains("已切换至观战模式", player.Lines[^1].Text);
		Assert.True(stub.IsSpectator);

		Assert.True(admin.TryExecute($"/deop {GuestId}"));
		Assert.Contains($"已撤销 player-{GuestId}", admin.Lines[^1].Text);
		Assert.True(player.TryExecute("/gamemode survivor"));
		Assert.Contains("已返回生存模式", player.Lines[^1].Text);
		Assert.False(stub.IsSpectator);
		Assert.True(player.TryExecute("/gamemode spectator"));
		Assert.Equal(ConsoleLineKind.Error, player.Lines[^1].Kind);
		Assert.False(stub.IsSpectator);
	}

	[Fact]
	public void ChineseAdmin_RefusalsNameTheirCauseAndKeepThePublicEnglishFallback()
	{
		var (host, _) = ChineseSession();
		var console = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute($"/op {HostId}"));
		Assert.Contains("主机在联机期间", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/op 0"));
		Assert.Contains("请指定一名已加入游戏的玩家", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/op 9999"));
		Assert.Contains("未知玩家 尚未连接", console.Lines[^1].Text);
		Assert.True(console.TryExecute($"/deop {GuestId}"));
		Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
		Assert.Contains($"player-{GuestId} 没有作弊指令权限", console.Lines[^1].Text);

		var permissions = host.Services.GetRequiredService<CheatPermissions>();
		Assert.False(permissions.Revoke(GuestId, out var refusal));
		Assert.Equal($"{GuestId} does not hold the cheat verbs.", refusal);
		Assert.True(permissions.Grant(GuestId, out var grant));
		Assert.Empty(grant);
	}

	[Fact]
	public void ChineseSpectator_UsesLocalizedUsageAndCameraResponses()
	{
		var stub = new StubSpectator { IsSpectator = true, IsWatching = true };
		var (host, _) = ChineseSession(stub);
		var console = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute("/gamemode"));
		Assert.Contains("当前为观战模式", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/spectate"));
		Assert.Contains("用法：/spectate <选择器>", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/spectate freefly"));
		Assert.Contains("用法：/spectate freefly", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/spectate freefly on"));
		Assert.Contains("已开启自由镜头", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/spectate freefly off"));
		Assert.Contains("已关闭自由镜头", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/spectate off"));
		Assert.Contains("已停止跟随", console.Lines[^1].Text);
		Assert.False(stub.IsWatching);
	}

	private static (TestNode Host, TestNode Guest) ChineseSession(StubSpectator? stub = null) =>
		CreateSession(services =>
		{
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LocalizationOptions>>(new MutableOptionsMonitor<LocalizationOptions>(new() { Language = "zh" })));
			services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<HostRulesOptions>>(new MutableOptionsMonitor<HostRulesOptions>(new() { AllowMemberCheatVerbs = true })));
			if (stub is not null)
			{
				Register(services, stub);
			}
		});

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

		public bool RefusesEnter { get; init; }

		public int ExitCalls { get; private set; }

		public bool TryWatch(ulong steamId)
		{
			IsWatching = true;
			return true;
		}

		public void StopWatching() => IsWatching = false;

		public bool TrySetFreeFly(bool wanted) => true;

		public bool EnterSpectatorMode()
		{
			if (RefusesEnter)
			{
				return false;
			}

			IsSpectator = true;
			IsCommandSpectator = true;
			return true;
		}

		public void ExitSpectatorMode()
		{
			ExitCalls++;
			IsCommandSpectator = false;
			IsSpectator = false;
			IsWatching = false;
		}
	}
}
