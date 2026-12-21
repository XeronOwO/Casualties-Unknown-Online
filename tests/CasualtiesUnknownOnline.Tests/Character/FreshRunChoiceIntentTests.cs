using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

public sealed class FreshRunChoiceIntentTests
{
	[Fact]
	public void FreshRunRequirementSurvivesRefusedInvitationAndOrdinaryRetry()
	{
		var intent = new FreshRunChoiceIntent();

		intent.Observe(freshRun: true);
		Assert.True(intent.Pending);

		// The guest can still be serving its previous run when the new-run invite arrives.
		// A later ordinary re-entry retry must retain the original character-choice requirement.
		intent.Observe(freshRun: false);
		Assert.True(intent.Pending);

		intent.Started();
		Assert.False(intent.Pending);
		intent.Observe(freshRun: false);
		Assert.False(intent.Pending);
	}

	[Fact]
	public void SessionEndDiscardsAnUnconsumedFreshRunRequirement()
	{
		var intent = new FreshRunChoiceIntent();
		intent.Observe(freshRun: true);

		intent.Reset();

		Assert.False(intent.Pending);
	}
}
