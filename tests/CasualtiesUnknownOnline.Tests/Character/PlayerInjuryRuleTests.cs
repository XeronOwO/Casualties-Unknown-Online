using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

/// <summary>
/// The injury trigger: a rise in any limb's bleed is the owner-judged injury that the plain report
/// may not carry, while the host's own decay and the 10 Hz row only lower the value. The epsilon
/// keeps float noise out and the smallest real wound well above it.
/// </summary>
public class PlayerInjuryRuleTests
{
	[Fact]
	public void SustainedBleedingReportsTheFirstRiseAndTheFinalValueWithoutStreamingEveryFrame()
	{
		var rule = new PlayerInjuryRule();
		var sent = 0;
		for (var frame = 0; frame < 120; frame++)
		{
			var time = frame * 1000 / 120;
			if (rule.Due(true, time))
			{
				rule.Sent(time);
				sent++;
			}
			else
			{
				Assert.NotEqual(0, frame);
				Assert.True(rule.Pending);
			}
		}

		Assert.Equal(10, sent);
		Assert.True(rule.Due(false, 1000));
		rule.Sent(1000);
		Assert.False(rule.Pending);
		Assert.False(rule.Due(false, 1200));
	}

	[Fact]
	public void AFullImmediateSnapshotCoversAnyPendingRiseAndANewBodyStartsFresh()
	{
		var rule = new PlayerInjuryRule();
		rule.Sent(int.MaxValue - 50);
		Assert.False(rule.Due(true, int.MaxValue));
		Assert.True(rule.Due(false, int.MinValue + 49));
		rule.Sent(int.MinValue + 49);
		Assert.False(rule.Due(false, int.MinValue + 200));
		Assert.True(rule.Due(true, 1000));
		rule.Sent(1000);
		Assert.False(rule.Due(true, 1001));
		rule.Reset();
		Assert.False(rule.Pending);
		Assert.True(rule.Due(true, 1002));
	}

	[Fact]
	public void ARiseBeyondTheEpsilonIsAnInjury() =>
		Assert.True(PlayerInjuryRule.AnyBleedRose([1f, 2f], [1f, 2.5f]));

	[Fact]
	public void ADecayIsNotAnInjury() =>
		Assert.False(PlayerInjuryRule.AnyBleedRose([5f, 0f], [4.9f, 0f]));

	[Fact]
	public void ClampingHealthyLimbsAfterCrystalHealingDoesNotReportTheWholeBodyAsInjured()
	{
		Assert.False(PlayerInjuryRule.AnyBleedRose([-10f, -1f, 8f], [0f, -0.5f, 7.99f]));
		Assert.False(PlayerInjuryRule.AnyBleedRose([-10f], [PlayerInjuryRule.BleedIncreaseEpsilon / 2f]));
		Assert.True(PlayerInjuryRule.AnyBleedRose([-10f, 8f], [0f, 9f]));
		Assert.True(PlayerInjuryRule.AnyBleedRose([-10f], [1f]));
	}

	[Fact]
	public void FloatNoiseIsNotAnInjury() =>
		Assert.False(PlayerInjuryRule.AnyBleedRose([5f], [5f + (PlayerInjuryRule.BleedIncreaseEpsilon / 2f)]));

	[Fact]
	public void AMismatchedLengthIsComparedOnTheCommonPart()
	{
		Assert.False(PlayerInjuryRule.AnyBleedRose([5f], [5f, 100f]));
		Assert.True(PlayerInjuryRule.AnyBleedRose([5f], [6f, 100f]));
	}
}
