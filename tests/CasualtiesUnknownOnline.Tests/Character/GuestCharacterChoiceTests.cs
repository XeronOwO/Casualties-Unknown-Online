using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

public sealed class GuestCharacterChoiceTests
{
	[Fact]
	public void OnlyASuccessfulEntryConsumesTheChoiceEvenInTheSameLobby()
	{
		var choice = new GuestCharacterChoice();
		Assert.True(choice.Confirm(0, true));
		choice.OnEntry(loading: false);
		Assert.False(choice.NeedsPicker(0, false, false));
		choice.OnEntry(loading: true);
		Assert.True(choice.NeedsPicker(0, false, false));
		Assert.True(choice.Confirm(1, true));
		Assert.False(choice.NeedsPicker(1, false, false));
		Assert.False(choice.NeedsPicker(0, false, true));
		choice.OnEntry(loading: true);
		Assert.True(choice.NeedsPicker(1, false, false));
	}

	[Fact]
	public void TheDefaultIndexAndHiddenStartCallsAreNotConsent()
	{
		var choice = new GuestCharacterChoice();
		Assert.False(choice.Confirm(0, pickerVisible: false));
		Assert.False(choice.Confirm(CharacterIndex.Unknown, true));
		Assert.False(choice.Confirm(CharacterIndex.Count, true));
		Assert.True(choice.NeedsPicker(0, tutorial: false, restoring: false));
	}

	[Fact]
	public void ANewChoiceOrNewSessionRequiresAnotherConfirmation()
	{
		var choice = new GuestCharacterChoice();
		Assert.True(choice.Confirm(2, true));
		Assert.False(choice.NeedsPicker(2, false, false));
		Assert.True(choice.NeedsPicker(1, false, false));
		Assert.True(choice.NeedsPicker(2, false, false));
		Assert.True(choice.Confirm(2, true));
		choice.Reset();
		Assert.True(choice.NeedsPicker(2, false, false));
	}

	[Fact]
	public void TheHostTutorialAndAReturningCharacterDoNotNeedNewSelections()
	{
		var choice = new GuestCharacterChoice();
		Assert.False(choice.NeedsPicker(0, true, false));
		Assert.False(choice.NeedsPicker(0, false, true));
	}
}
