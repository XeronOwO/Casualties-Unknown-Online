using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

public sealed class FreshRunChoiceIntentTests
{
	[Fact]
	public void FreshRunRequirementSurvivesRefusedInvitationAndOrdinaryRetry()
	{
		var intent = new FreshRunChoiceIntent();

		intent.Observe(16, freshRun: true);
		Assert.True(intent.RequiredFor(16));

		// The guest can still be serving its previous run when the new-run invite arrives.
		// A later ordinary re-entry retry must retain the original character-choice requirement.
		intent.Observe(16, freshRun: false);
		Assert.True(intent.RequiredFor(16));

		intent.Started(16);
		Assert.False(intent.RequiredFor(16));
		intent.Observe(16, freshRun: false);
		Assert.False(intent.RequiredFor(16));
	}

	[Fact]
	public void SessionEndDiscardsAnUnconsumedFreshRunRequirement()
	{
		var intent = new FreshRunChoiceIntent();
		intent.Observe(16, freshRun: true);

		intent.Reset();

		Assert.False(intent.RequiredFor(16));
	}

	[Fact]
	public void LoadingRetriesCannotReopenThePickerOnContinue()
	{
		var intent = new FreshRunChoiceIntent();
		intent.Observe(16, freshRun: true);
		intent.Started(16);
		intent.Observe(16, freshRun: true);
		intent.Observe(16, freshRun: false);
		Assert.False(intent.RequiredFor(16));

		intent.Observe(17, freshRun: true);
		Assert.True(intent.RequiredFor(17));
	}

	[Fact]
	public void StartingTheOldWorldDoesNotConsumeAnInviteForAnotherRun()
	{
		var intent = new FreshRunChoiceIntent();
		intent.Observe(16, freshRun: true);
		intent.Observe(17, freshRun: true);
		intent.Started(16);
		intent.Observe(17, freshRun: false);

		Assert.True(intent.RequiredFor(17));
		Assert.False(intent.RequiredFor(16));
	}

	[Fact]
	public void AnUnconsumedChoiceCannotEraseARestoreFromAnotherRun()
	{
		var intent = new FreshRunChoiceIntent();
		intent.Observe(17, freshRun: true);
		intent.Observe(16, freshRun: false);
		Assert.False(intent.RequiredFor(16));
		Assert.False(intent.RequiredFor(17));

		intent.Started(16);
		intent.Reset();
		intent.Observe(16, freshRun: true);
		Assert.True(intent.RequiredFor(16));
	}
}
