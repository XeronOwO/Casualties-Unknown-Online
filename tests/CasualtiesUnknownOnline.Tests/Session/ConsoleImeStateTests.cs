using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ConsoleImeStateTests
{
	[Fact]
	public void InitialState_IsNotComposing()
	{
		var state = new ConsoleImeState();

		Assert.False(state.IsComposing);
		Assert.Equal("", state.Composition);
	}

	[Fact]
	public void NonEmptyComposition_IsComposingAndExposesComposition()
	{
		var state = new ConsoleImeState();
		state.Update("nihao", 1);

		Assert.True(state.IsComposing);
		Assert.Equal("nihao", state.Composition);
		Assert.True(state.ConsumesKey(1, enterOrEscape: false));
		Assert.True(state.ConsumesKey(1, enterOrEscape: true));
		Assert.False(state.ShouldCloseOnEnter(1, ""));
	}

	[Fact]
	public void EmptyAfterComposition_StopsComposing()
	{
		var state = new ConsoleImeState();
		state.Update("nihao", 1);
		state.Update("", 2);

		Assert.False(state.IsComposing);
	}

	[Fact]
	public void NullComposition_IsTreatedAsEmpty()
	{
		var state = new ConsoleImeState();
		state.Update(null, 1);

		Assert.False(state.IsComposing);
		Assert.Equal("", state.Composition);
	}

	[Fact]
	public void Clear_ResetsComposition()
	{
		var state = new ConsoleImeState();
		state.Update("nihao", 1);
		state.Clear();

		Assert.False(state.IsComposing);
		Assert.Equal("", state.Composition);
	}

	[Theory]
	[InlineData("")]
	[InlineData(null)]
	public void CompositionEndsBeforeUpdate_ConfirmDoesNotCloseEmptyChatOrSubmitCommittedText(string? ended)
	{
		var state = new ConsoleImeState();
		state.Update("nihao", 12);
		state.Update(ended, 13);
		Assert.False(state.ShouldCloseOnEnter(13, ""));

		// Separate IMGUI events carry the committed characters and the Return key.
		state.Update("", 13);
		Assert.False(state.ConsumesKey(13, enterOrEscape: false));
		state.Update("", 13);
		Assert.True(state.ConsumesKey(13, enterOrEscape: true));

		state.Update("", 14);
		Assert.False(state.ConsumesKey(14, enterOrEscape: true));
		Assert.False(state.ShouldCloseOnEnter(14, "draft"));
	}

	[Fact]
	public void GuiClosesFirst_UpdateCannotReopenWithTheSameReturn()
	{
		var state = new ConsoleImeState();
		Assert.True(state.TryClaimEnter(20));
		state.Clear();
		Assert.False(state.TryClaimEnter(20));
		Assert.True(state.TryClaimEnter(21));
	}

	[Fact]
	public void GuiSubmitsFirst_UpdateCannotCloseTheClearedLine()
	{
		var state = new ConsoleImeState();
		Assert.True(state.TryClaimEnter(20));
		Assert.False(state.ShouldCloseOnEnter(20, ""));
		Assert.True(state.ShouldCloseOnEnter(21, ""));
	}

	[Fact]
	public void UpdateOpensFirst_GuiIgnoresOpenerAndCanSubmitTheNextLine()
	{
		var state = new ConsoleImeState();
		Assert.True(state.TryClaimEnter(20));
		state.Clear();
		Assert.False(state.TryClaimEnter(20));
		Assert.False(state.ShouldCloseOnEnter(21, "draft"));
		Assert.True(state.TryClaimEnter(21));
		Assert.False(state.TryClaimEnter(21));
	}

	[Fact]
	public void CompositionEndsInsideOnGui_EscapeCancelsOnlyTheCandidate()
	{
		var state = new ConsoleImeState();
		state.Update("ni", 3);
		state.Update("", 3);
		Assert.True(state.ConsumesKey(3, enterOrEscape: true));
		state.Update("", 4);
		Assert.False(state.ConsumesKey(4, enterOrEscape: true));
		Assert.True(state.ShouldCloseOnEnter(4, ""));
	}

	[Fact]
	public void ReopeningAfterCancellation_ResetsKeyOwnershipEvenInTheSameFrame()
	{
		var state = new ConsoleImeState();
		state.Update("ni", 1);
		state.Update("", 2);
		state.Clear();
		Assert.False(state.ConsumesKey(2, enterOrEscape: true));
	}

	[Theory]
	[InlineData("", true)]
	[InlineData("   ", true)]
	[InlineData("/help", false)]
	[InlineData("draft", false)]
	public void EnterInUpdate_ClosesOnlyAnEmptyLineWithoutComposition(string text, bool closes)
	{
		var state = new ConsoleImeState();
		state.Update("", 0);
		Assert.Equal(closes, state.ShouldCloseOnEnter(0, text));
	}
}
