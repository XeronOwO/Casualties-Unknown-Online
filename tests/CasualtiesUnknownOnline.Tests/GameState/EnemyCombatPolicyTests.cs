using CasualtiesUnknownOnline.GameState.Domains.Entities;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.GameState;

public class EnemyCombatPolicyTests
{
	private static readonly EnemyTargetFact Host = new(100, (3, 4), true, true);
	private static readonly EnemyTargetFact Member = new(2, (0, -5), false, true);
	private static readonly EnemyTargetFact Other = new(1, (5, 0), false, false);

	[Fact]
	public void SelectionDoesNotDependOnArrivalOrder()
	{
		EnemyTargetFact[][] pairs = [[Member, Other], [Other, Member]];
		foreach (var pair in pairs)
		{
			Assert.Equal(Other, EnemyCombatPolicy.SelectNearest(pair, default, 6));
			Assert.Equal(Host, EnemyCombatPolicy.SelectNearest([Host, .. pair], default, 6));
			Assert.Equal(Host, EnemyCombatPolicy.SelectNearest([.. pair, Host], default, 6));
			Assert.Equal(Member, EnemyCombatPolicy.SelectNearest(pair, default, 6, requireBody: true));
		}
	}

	[Fact]
	public void StrictRangeAndClosestPointSurviveTranslation()
	{
		Assert.Null(EnemyCombatPolicy.SelectNearest([Host, Member], default, 5));
		Assert.Equal(Member, EnemyCombatPolicy.SelectNearest([Host, Member], (0, -4), 2));
		Assert.Equal(Host, EnemyCombatPolicy.SelectNearest([Member, Host], (3, 4), 2));
		Assert.Null(EnemyCombatPolicy.SelectNearest([Other], default, 64, requireBody: true));
		Assert.Equal(64f, EnemyCombatPolicy.CrystalCloseRange);
	}

	[Fact]
	public void MissingPlayersAndInvalidCoordinatesDoNotBecomeTargets()
	{
		Assert.Null(EnemyCombatPolicy.SelectNearest([], default, 8));
		Assert.Null(EnemyCombatPolicy.SelectNearest([default, Member with { Position = (float.NaN, 0) },
			Other with { Position = (0, float.NegativeInfinity) }], default, 8));
		Assert.Null(EnemyCombatPolicy.SelectNearest([Host], (0, float.NaN), 8));
	}

	[Fact]
	public void SpiderKeepsNativeLimbOnATieAndDoesNotInventALocalOverlap()
	{
		Assert.Null(EnemyCombatPolicy.CloserRemote([Host, Member], default, 8, (3, 4)));
		Assert.Null(EnemyCombatPolicy.CloserRemote([Host, Member], default, 8, (1, 1)));
		Assert.Null(EnemyCombatPolicy.CloserRemote([Host], default, 8, null));
		Assert.Null(EnemyCombatPolicy.CloserRemote([Member], default, 5, null));
		Assert.Equal(Other, EnemyCombatPolicy.CloserRemote([Other], default, 8, null));
		Assert.Equal(Other, EnemyCombatPolicy.CloserRemote([Host, Other], default, 8, (6, 0)));
	}

	[Theory]
	[InlineData(0f, 0f, true)]
	[InlineData(-0.2f, 0f, true)]
	[InlineData(0.01f, 0f, false)]
	[InlineData(0f, 0.01f, false)]
	[InlineData(1f, 1f, false)]
	public void BiteUsesTheNativeCooldownAndStun(float cooldown, float stun, bool allowed)
	{
		var choice = EnemyCombatPolicy.SelectBiteVictim([Host, Member], (0, -4), cooldown, stun);
		Assert.Equal(allowed ? Member : (EnemyTargetFact?)null, choice);
	}

	[Fact]
	public void BiteRequiresAPlayerInsideContactRange()
	{
		Assert.Equal(1.5f, EnemyCombatPolicy.SpiderBiteRange);
		Assert.Null(EnemyCombatPolicy.SelectBiteVictim([Member], (0, -3.5f), 0, 0));
		Assert.Null(EnemyCombatPolicy.SelectBiteVictim([], default, 0, 0));
		Assert.Equal(Host, EnemyCombatPolicy.SelectBiteVictim([Host], (3, 4), 0, 0));
	}

	[Theory]
	[InlineData(1f, 0.5f, 1f)]
	[InlineData(49.999f, 0f, 49.999f)]
	[InlineData(50f, 1f, 1f)]
	[InlineData(100f, 49.999f, 49.999f)]
	[InlineData(100f, 50f, 100f)]
	[InlineData(100f, 51f, 100f)]
	public void OnlyARemotePlayerInsideTheNativeRadiusExtendsItemContact(float local, float remote, float expected)
	{
		var distance = EnemyCombatPolicy.ItemContactDistance([Host, Member with { Position = (remote, 0) }], default, local);
		Assert.Equal(expected, distance);
		Assert.Equal(local, EnemyCombatPolicy.ItemContactDistance([], default, local));
	}
}
