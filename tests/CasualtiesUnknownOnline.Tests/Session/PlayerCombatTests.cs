using System;
using System.Collections.Generic;
using System.Numerics;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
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

	[Theory]
	[InlineData(true, true, StrikeKind.Blade)]
	[InlineData(false, true, StrikeKind.Blade)]
	[InlineData(true, false, StrikeKind.Hammer)]
	[InlineData(false, false, StrikeKind.Claw)]
	[InlineData(true, true, StrikeKind.Bullet)]
	[InlineData(false, true, StrikeKind.Tool)]
	public void OneSwingIsFinalBeforeTheVictimCanMoveOrReply(bool startsInReach, bool hostStrikes, StrikeKind kind)
	{
		using var pair = new Pair();
		pair.Network.SetFaults(1001, 2001, new LinkFaults { DelayMs = 500 });
		pair.Network.SetFaults(2001, 1001, new LinkFaults { DelayMs = 500 });
		var (attacker, target) = hostStrikes ? (pair.A, pair.B) : (pair.B, pair.A);
		target.At = startsInReach ? 13 : null;
		attacker.Strike(Swing with { Kind = kind });
		var expected = startsInReach ? 1 : 0;
		Assert.Equal(expected, attacker.Confirmed);
		Assert.Equal(0, target.Hits);
		target.At = startsInReach ? null : 13;
		target.Blocked = true;
		pair.Network.Advance(500);
		Assert.Equal(expected, target.Hits);
		Assert.Equal(expected, attacker.Confirmed);
		Assert.Equal(0, target.Seen);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void TheOriginalRecoveryCoversTheGapBetweenMissAndHitEvenWithoutDelivery(bool drop)
	{
		using var pair = new Pair();
		pair.Network.SetFaults(2001, 1001, new LinkFaults
		{
			DelayMs = 600,
			DropMessageId = drop ? NetMsg.PlayerStrike : null,
		});
		pair.B.Strike(Swing);
		Assert.Equal(1, pair.B.Confirmed);
		var cooldown = MeleeRecovery.Committed(0.35f, 0.35f, 0.66f, pair.B.Confirmed == 1);
		pair.Network.Advance(400);
		Assert.True(cooldown > 0.4f);
		Assert.Equal(0, pair.A.Hits);
		pair.Network.Advance(200);
		Assert.Equal(drop ? 0 : 1, pair.A.Hits);
		Assert.Equal(1, pair.B.Confirmed);
		Assert.Equal(0.8085f, cooldown, 4);
	}

	[Fact]
	public void PoseTokenSurvivesTheStreamButNeverMovesToAnotherBodyOrLife()
	{
		var local = new PlayerEntity(1, default, true);
		var remote = new PlayerEntity(1, default, false);
		local.TrackBody(-44, true);
		local.ToWirePlayerStreamState().ApplyTo(remote);
		var token = remote.BodyToken;
		local.TrackBody(-44, true);
		Assert.True(local.OwnsBody(-44, token));
		Assert.False(local.OwnsBody(-45, token));
		local.TrackBody(-45, true);
		Assert.False(local.OwnsBody(-45, token));
		var next = local.BodyToken;
		local.TrackBody(-45, false);
		Assert.Equal(0UL, local.BodyToken);
		local.TrackBody(-45, true);
		Assert.False(local.OwnsBody(-45, next));
		local.ClearBodyState();
		Assert.Equal(0UL, local.BodyToken);
	}

	[Fact]
	public void SweptBoxCatchesEdgesWhilePelletsAndPulsesNeedActualRayContact()
	{
		foreach (var kind in Enum.GetValues<StrikeKind>())
		{
			var strike = Swing with { Kind = kind };
			var contact = new StrikeIntersection(strike);
			contact.Box(new Vector2(15.7f, 11.8f), new Vector2(0.4f, 0), new Vector2(0, 0.3f));
			Assert.Equal(strike.Wide, float.IsFinite(contact.Distance));
			if (strike.Wide)
			{
				Assert.True(strike.Contains(1, contact.Point.X, contact.Point.Y));
			}
			contact.Circle(new Vector2(13, 10), 0.25f);
			Assert.Equal(2.75f, contact.Distance, 4);
			contact.Box(new Vector2(12, 10), new Vector2(0.5f, 0.5f), new Vector2(-0.25f, 0.25f));
			Assert.Equal(strike.Wide ? 1.25f : 1.5f, contact.Distance, 4);
			Assert.True(strike.Contains(1, contact.Point.X, contact.Point.Y));
		}
	}

	[Fact]
	public void AngledStrikeRejectsTheFarSideAndHitsInsideTheRotatedLimb()
	{
		var shot = Swing with { Kind = StrikeKind.Bullet, Dx = -0.6f, Dy = 0.8f };
		var contact = new StrikeIntersection(shot);
		contact.Circle(new Vector2(10.6f, 9.2f), 0.5f);
		contact.Box(new Vector2(6.4f, 14.8f), new Vector2(0.5f, 0), new Vector2(0, 0.5f));
		Assert.False(float.IsFinite(contact.Distance));
		contact.Circle(new Vector2(8.2f, 12.4f), 0.5f);
		Assert.Equal(2.5f, contact.Distance, 4);
		Assert.True(shot.Contains(1, contact.Point.X, contact.Point.Y));
	}

	private sealed class Arena(Dictionary<ulong, Arena> players) : IPlayerCombatWorld
	{
		internal ulong Body = 9;
		internal bool Blocked;
		internal float? At = 13;
		internal int Hits;
		internal int Confirmed;
		internal int Seen;
		internal PlayerCombat Combat = null!;

		public PlayerContact? Trace(ulong target, PlayerStrike strike)
		{
			Seen++;
			return !Blocked && players.TryGetValue(target, out var player) && player.At is { } x
				? new PlayerContact(target, player.Body, 1, x, 10)
				: null;
		}

		public bool Injure(PlayerStrike strike, PlayerContact contact)
		{
			if (Body != contact.Body)
			{
				return false;
			}
			Hits++;
			return true;
		}

		internal void Strike(PlayerStrike strike)
		{
			if (Combat.Trace(strike) is { } hit && Combat.Commit(strike, hit))
			{
				Confirmed++;
			}
		}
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

		private readonly Dictionary<ulong, Arena> _players = [];

		internal Arena Enter(TestNode node)
		{
			node.Session.ReportSceneState(SceneStateType.InWorld, "level1");
			WorldGenerationReports.CommitRun(node, 0);
			var arena = new Arena(_players) { Combat = node.Services.GetRequiredService<PlayerCombat>() };
			_players[node.SteamId] = arena;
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
		var replacement = pair.Enter(fresh);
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
		Assert.Equal(3, pair.A.Seen);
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
	[InlineData("disconnect")]
	[InlineData("leave")]
	public void RetiredHandsAndBodiesNeverReceiveOldWoundsOrRefundTheAttacker(string change)
	{
		using var pair = new Pair();
		pair.Network.SetFaults(2001, 1001, new LinkFaults { DelayMs = 65 });
		pair.B.Strike(Swing);
		Assert.Equal(1, pair.B.Confirmed);
		Assert.Equal(0, pair.A.Hits);
		switch (change)
		{
			case "respawn":
				pair.A.Body++;
				break;
			case "disabled":
				pair.Options.Set(new HostRulesOptions());
				pair.Options.Set(new HostRulesOptions { PvpEnabled = true });
				pair.Host.Update();
				break;
			case "disconnect":
				((ISessionControl)pair.Host.Session).RemoveGuestMember(2001);
				break;
			case "leave":
				pair.Host.Session.ReportSceneState(SceneStateType.InMenu, "menu");
				break;
		}
		pair.Network.Advance(65);
		Assert.Equal(0, pair.A.Hits);
		Assert.Equal(1, pair.B.Confirmed);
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
		var other = pair.Enter(third);
		pair.A.At = hostX;
		other.At = otherX;
		pair.B.Strike(Swing);
		Assert.Equal(0, other.Seen);
		Assert.Equal(2, pair.B.Seen);
		Assert.Equal(hostHits, pair.A.Hits);
		Assert.Equal(1 - hostHits, other.Hits);
		Assert.Equal(1, pair.B.Confirmed);
	}
}
