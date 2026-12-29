using System;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class PlayerCombatTests
{
	private static readonly PlayerStrike Swing = new(StrikeKind.Blade, 10, 10, 1, 0, 5, 50, 200);

	[Fact]
	public void RecoveryFollowsTheCommittedWeaponAndCannotDoubleAnExistingContact()
	{
		var blade = MeleeRecovery.Committed(0.35f, 0.35f, 0.66f, true);
		var hammer = MeleeRecovery.Committed(0.66f, 0.66f, 0.72f, true);
		Assert.Equal(0.35f, MeleeRecovery.Committed(0.35f, 0.35f, 0.66f, false));
		Assert.True(hammer > blade && blade > 0.35f);
		Assert.Equal(hammer, MeleeRecovery.Committed(hammer, 0.66f, 0.72f, true));
		Assert.True(hammer * MeleeRecovery.Multiplier(10f, 0.35f, true, true) > hammer);
		Assert.Equal(1f, MeleeRecovery.Multiplier(10f, 0.35f, false, false));
		Assert.Equal(380, NativeContactCost.Uses("machete"));
		Assert.Equal(800, NativeContactCost.Uses("sledgehammer"));
		Assert.Equal(-420, NativeContactCost.Uses("heavydrill"));
		Assert.Equal(0, NativeContactCost.Uses("another_mod:machete"));
	}

	[Fact]
	public void BladesBleedHammersFractureAndPoweredToolsDoNotMultiplyCraftingQuality()
	{
		var blade = PlayerInjury.From(StrikeKind.Blade, 50, 1);
		var hammer = PlayerInjury.From(StrikeKind.Hammer, 60, 1);
		Assert.True(blade.Bleed > hammer.Bleed);
		Assert.True(hammer.Fracture > blade.Fracture);
		Assert.True(hammer.Internal > blade.Internal);
		var idle = PlayerInjury.From(StrikeKind.Blade, 100, 1);
		var powered = PlayerInjury.From(StrikeKind.Blade, 300, 1);
		Assert.True(powered.Skin > idle.Skin && idle.Skin > blade.Skin);
		Assert.True(powered.Skin < 3 * blade.Skin);
		foreach (var kind in Enum.GetValues<StrikeKind>())
		{
			var bare = PlayerInjury.From(kind, 60, 1);
			var protectedLimb = PlayerInjury.From(kind, 60, 2);
			Assert.Equal(bare.Pain / 2, protectedLimb.Pain);
			Assert.Equal(bare.Muscle / 2, protectedLimb.Muscle);
			Assert.Equal(bare.Bleed / 2, protectedLimb.Bleed);
			Assert.True(protectedLimb.Fracture < bare.Fracture);
			Assert.True(protectedLimb.Wear > 0);
		}
	}

	private sealed class Arena : IPlayerCombatWorld
	{
		internal int Body = 9;
		internal bool Blocked;
		internal float? At = 13;
		internal int Hits;
		internal int Confirmed;
		internal int Seen;
		internal PlayerCombat Combat = null!;
		public PlayerContact? Observe(PlayerStrike strike)
		{
			Seen++;
			return At.HasValue ? new PlayerContact(Body, 1, At.Value, 10) : null;
		}
		public bool Clear(PlayerStrike strike, float x, float y) => !Blocked;
		public bool Injure(PlayerStrike strike, PlayerContact contact)
		{
			if (Body != contact.Body)
			{
				return false;
			}
			Hits++;
			return true;
		}
		internal void Strike(PlayerStrike strike) => Combat.Attack(strike, (_, _) => Confirmed++);
	}

	private sealed class Pair : IDisposable
	{
		internal readonly MutableOptionsMonitor<HostRulesOptions> Options = new(new HostRulesOptions { PvpEnabled = true });
		internal readonly TestNode Host, Guest;
		internal readonly FakeNetwork Network;
		internal readonly Arena A, B;

		internal Pair()
		{
			(Host, Guest, Network) = TestNode.CreatePairWithNetwork(1001, 2001, 9001,
				s => s.AddSingleton<IOptionsMonitor<HostRulesOptions>>(Options));
			A = Enter(Host);
			B = Enter(Guest);
			Host.Update();
			Guest.Update();
		}

		internal static Arena Enter(TestNode node)
		{
			node.Session.ReportSceneState(SceneStateType.InWorld, "level1");
			WorldGenerationReports.CommitRun(node, 0);
			var arena = new Arena { Combat = node.Services.GetRequiredService<PlayerCombat>() };
			arena.Combat.World = arena;
			return arena;
		}

		public void Dispose()
		{
			Guest.Dispose();
			Host.Dispose();
		}
	}

	[Theory]
	[InlineData(0)]
	[InlineData(65)]
	public void BothRolesCanStrikeAndDuplicateTrafficNeverRepeatsAHitOrItsCost(int delay)
	{
		using var pair = new Pair();
		pair.Network.SetFaults(1001, 2001, new LinkFaults { Duplicate = true, DelayMs = delay });
		pair.Network.SetFaults(2001, 1001, new LinkFaults { Duplicate = true, DelayMs = delay });
		pair.A.Strike(Swing);
		pair.B.Strike(Swing);
		if (delay != 0)
		{
			Assert.Equal(0, pair.A.Hits + pair.B.Hits);
			for (var i = 0; i < 4; i++)
			{
				pair.Network.Advance(delay);
			}
		}
		Assert.Equal(1, pair.A.Hits);
		Assert.Equal(1, pair.B.Hits);
		Assert.Equal(1, pair.A.Confirmed);
		Assert.Equal(1, pair.B.Confirmed);
		Assert.Equal(1, pair.B.Seen);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void AReconnectedAttackerCanStartAtTheFirstStrikeAgain(bool inWorld)
	{
		using var pair = new Pair();
		pair.B.Strike(Swing);
		Assert.Equal(1, pair.A.Hits);
		pair.Guest.Steam.FireLobbyLeft(9001);
		var steam = new FakeSteamService(2001) { LobbyOwner = 1001, LobbyMembers = [1001, 2001] };
		using var fresh = TestNode.Create(2001, pair.Network, steam, pair.Host.Clock, pumpFirstFrame: true);
		if (inWorld)
		{
			fresh.Session.ReportSceneState(SceneStateType.InWorld, "level1");
		}
		steam.FireLobbyEntered(9001);
		var replacement = Pair.Enter(fresh);
		pair.Host.Update();
		fresh.Update();
		Assert.True(replacement.Combat.Enabled);
		replacement.Strike(Swing);
		Assert.Equal(2, pair.A.Hits);
		Assert.Equal(1, replacement.Confirmed);
	}

	[Fact]
	public void DodgeWallAndOutOfReachReportsDoNotWoundOrSpendWear()
	{
		using var pair = new Pair();
		pair.B.At = null;
		pair.A.Strike(Swing);
		pair.B.At = 16;
		pair.A.Strike(Swing);
		pair.B.At = 13;
		pair.A.Blocked = true;
		pair.A.Strike(Swing);
		Assert.Equal(3, pair.B.Seen);
		Assert.Equal(0, pair.B.Hits);
		Assert.Equal(0, pair.A.Confirmed);
	}

	[Fact]
	public void EachPelletAndToolPulseIsIndependent()
	{
		using var pair = new Pair();
		pair.B.Strike(Swing with { Kind = StrikeKind.Bullet });
		pair.B.Strike(Swing with { Kind = StrikeKind.Bullet });
		pair.B.Strike(Swing with { Kind = StrikeKind.Tool });
		pair.B.Strike(Swing with { Power = float.NaN });
		pair.B.Strike(Swing with { Reach = 100 });
		pair.B.Strike(Swing with { Dx = 2 });
		Assert.Equal(3, pair.A.Hits);
		Assert.Equal(3, pair.B.Confirmed);
	}

	[Theory]
	[InlineData("respawn")]
	[InlineData("disabled")]
	[InlineData("expired")]
	[InlineData("disconnect")]
	[InlineData("leave")]
	[InlineData("dodge")]
	[InlineData("hit")]
	public void DelayedWitnessBelongsToOneBodySceneAndActivation(string change)
	{
		using var pair = new Pair();
		pair.Network.SetFaults(1001, 2001, new LinkFaults { DelayMs = 65 });
		pair.Network.SetFaults(2001, 1001, new LinkFaults { DelayMs = 65 });
		pair.A.Strike(Swing);
		if (change == "dodge")
		{
			pair.B.At = null;
		}
		pair.Network.Advance(65);
		Assert.Equal(1, pair.B.Seen);
		Assert.Equal(0, pair.B.Hits);
		switch (change)
		{
			case "respawn":
				pair.B.Body++;
				break;
			case "disabled":
				pair.Options.Set(new HostRulesOptions());
				pair.Options.Set(new HostRulesOptions { PvpEnabled = true });
				pair.Host.Update();
				break;
			case "expired":
				pair.Network.Advance(450);
				break;
			case "disconnect":
				((ISessionControl)pair.Host.Session).RemoveGuestMember(2001);
				break;
			case "leave":
				pair.Guest.Session.ReportSceneState(SceneStateType.InMenu, "menu");
				break;
		}
		for (var i = 0; i < 3; i++)
		{
			pair.Network.Advance(65);
		}
		Assert.Equal(change == "hit" ? 1 : 0, pair.B.Hits);
		Assert.Equal(pair.B.Hits, pair.A.Confirmed);
	}

	[Theory]
	[InlineData(12, 14, 1)]
	[InlineData(14, 12, 0)]
	[InlineData(12, 12, 1)]
	public void GuestAgainstGuestOnlyTheClosestBodyIsHurt(float hostX, float otherX, int hostHits)
	{
		using var pair = new Pair();
		var steam = new FakeSteamService(3001) { LobbyOwner = 1001, LobbyMembers = [1001, 2001, 3001] };
		using var third = TestNode.Create(3001, pair.Network, steam, pair.Host.Clock, pumpFirstFrame: true);
		pair.Host.Steam.LobbyMembers = [1001, 2001, 3001];
		steam.FireLobbyEntered(9001);
		var other = Pair.Enter(third);
		pair.A.At = hostX;
		other.At = otherX;
		pair.B.Strike(Swing);
		Assert.Equal(1, other.Seen);
		Assert.Equal(hostHits, pair.A.Hits);
		Assert.Equal(1 - hostHits, other.Hits);
		Assert.Equal(1, pair.B.Confirmed);
	}
}
