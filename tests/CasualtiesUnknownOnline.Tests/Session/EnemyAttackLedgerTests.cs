using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The victim-side attack identity ledger: one announced attack applies at most
/// once, whatever the transport does with the message. This is what makes "the
/// attack was announced twice" and "an older announcement arrived late" harmless
/// without any window keyed on the peer's latency.
/// </summary>
public class EnemyAttackLedgerTests
{
	private static readonly NetworkEntityId Enemy = new(7, 3, 0);
	private static readonly NetworkEntityId OtherEnemy = new(7, 4, 0);

	[Theory]
	[InlineData(EnemyAttackKind.SpiderBite)]
	[InlineData(EnemyAttackKind.SpiderChase)]
	[InlineData(EnemyAttackKind.CrystalLunge)]
	[InlineData(EnemyAttackKind.GuardShot)]
	[InlineData(EnemyAttackKind.GuardSwing)]
	public void BothOrdersDeliverOnceWhenTheCopyIsReady(EnemyAttackKind kind)
	{
		foreach (var ready in new[] { true, false })
		{
			var ledger = new EnemyAttackLedger();
			var judged = new List<EnemyAttackMsg>();
			var message = Notice(Enemy, 1, kind);
			ledger.Receive(message, 100);
			ledger.Drain(100, _ => ready, judged.Add);
			Assert.Equal(ready, judged.Count == 1);
			ledger.Receive(message, 112);
			ledger.Drain(157, _ => true, judged.Add);
			ledger.Receive(message, 170);
			ledger.Drain(170, _ => true, judged.Add);
			Assert.Same(message, Assert.Single(judged));
		}
	}

	[Fact]
	public void UnboundEnemiesDoNotBlockOthersOrLoseTheChaseBeforeABite()
	{
		var ledger = new EnemyAttackLedger();
		var actions = new List<EnemyAttackKind>();
		ledger.Receive(Notice(Enemy, 2, EnemyAttackKind.SpiderChase), 0);
		ledger.Receive(Notice(Enemy, 3), 10);
		ledger.Receive(Notice(Enemy, 1), 12);
		ledger.Receive(Notice(OtherEnemy, 1, EnemyAttackKind.CrystalLunge), 13);
		ledger.Drain(13, id => id == OtherEnemy, msg => actions.Add(msg.Kind));
		Assert.Equal(EnemyAttackKind.CrystalLunge, Assert.Single(actions));
		ledger.Drain(57, _ => true, msg => actions.Add(msg.Kind));
		Assert.Equal(new[] { EnemyAttackKind.CrystalLunge, EnemyAttackKind.SpiderChase, EnemyAttackKind.SpiderBite }, actions);
	}

	[Fact]
	public void TimeoutRemovalAndLayerResetCancelPendingNoticesWithoutRevivingDuplicates()
	{
		var ledger = new EnemyAttackLedger();
		var judged = new List<EnemyAttackMsg>();
		ledger.Receive(Notice(Enemy, 1), 0);
		ledger.Receive(Notice(OtherEnemy, 1), 20);
		ledger.Remove(OtherEnemy);
		ledger.Drain(250, _ => true, judged.Add);
		Assert.False(ledger.HasPending);
		ledger.Receive(Notice(Enemy, 1), 251);
		ledger.Receive(Notice(OtherEnemy, 1), 252);
		ledger.Receive(Notice(Enemy, 2), 254);
		ledger.ClearPending();
		ledger.Receive(Notice(Enemy, 2), 255);
		ledger.Drain(260, _ => true, judged.Add);
		Assert.Empty(judged);
		ledger.Reset();
		ledger.Receive(Notice(Enemy, 1), int.MaxValue - 200);
		ledger.Drain(int.MinValue + 48L, _ => true, judged.Add);
		Assert.Single(judged);
	}

	[Fact]
	public void AFullBufferKeepsRecentNoticesWithoutReopeningEvictedIdentities()
	{
		var ledger = new EnemyAttackLedger();
		for (uint seq = 1; seq <= 129; seq++)
		{
			ledger.Receive(Notice(Enemy, seq), 0);
		}
		ledger.Receive(Notice(Enemy, 1), 1);
		var sequences = new List<uint>();
		ledger.Drain(3, _ => true, msg => sequences.Add(msg.AttackSeq));
		Assert.Equal(128, sequences.Count);
		Assert.Equal(2u, sequences[0]);
		Assert.Equal(129u, sequences[^1]);
	}

	private static EnemyAttackMsg Notice(NetworkEntityId id, uint seq, EnemyAttackKind kind = EnemyAttackKind.SpiderBite) =>
		new() { EnemyId = id.ToNetworkEntityIdMsg(), AttackSeq = seq, Kind = kind };

	[Fact]
	public void FirstAnnouncement_IsJudged()
	{
		var ledger = new EnemyAttackLedger();

		Assert.True(ledger.ShouldJudge(Enemy, 1));
	}

	[Fact]
	public void RepeatedAnnouncement_IsNotJudgedTwice()
	{
		var ledger = new EnemyAttackLedger();

		Assert.True(ledger.ShouldJudge(Enemy, 1));
		Assert.False(ledger.ShouldJudge(Enemy, 1));
	}

	[Fact]
	public void StaleAnnouncement_ArrivingAfterANewerOne_IsIgnored()
	{
		var ledger = new EnemyAttackLedger();

		Assert.True(ledger.ShouldJudge(Enemy, 5));
		Assert.False(ledger.ShouldJudge(Enemy, 4));
	}

	[Fact]
	public void ANewerAnnouncement_IsJudged_EvenWhenThePreviousOneMissed()
	{
		var ledger = new EnemyAttackLedger();

		Assert.True(ledger.ShouldJudge(Enemy, 5));
		Assert.True(ledger.ShouldJudge(Enemy, 6));
	}

	[Fact]
	public void TwoEnemies_KeepSeparateIdentities()
	{
		var ledger = new EnemyAttackLedger();

		Assert.True(ledger.ShouldJudge(Enemy, 3));
		Assert.True(ledger.ShouldJudge(OtherEnemy, 1));
		Assert.False(ledger.ShouldJudge(OtherEnemy, 1));
	}

	[Fact]
	public void MissingIdentity_FailsClosed()
	{
		var ledger = new EnemyAttackLedger();

		Assert.False(ledger.ShouldJudge(Enemy, 0));
		Assert.True(ledger.ShouldJudge(Enemy, 1), "a malformed announcement must not consume the enemy's identity");
	}

	[Fact]
	public void AnotherGenerationOfTheSameCounter_IsADifferentEnemy()
	{
		var ledger = new EnemyAttackLedger();

		Assert.True(ledger.ShouldJudge(Enemy, 9));
		Assert.True(ledger.ShouldJudge(new NetworkEntityId(8, 3, 0), 1), "the enemy id carries the epoch, so a new generation starts fresh");
	}
}
