using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Persistence;

public class CharacterClaimAfterTheCutTests
{
	private static readonly string Key = PlayerKey.ForDirect(new string('d', 64));
	private static readonly SavedCharacter Stored = new(Key, new CharacterDataMsg(), "Twin");

	[Fact]
	public void DuplicateNamesDoNotMatterAndRenamingDoesNotLoseTheCharacter()
	{
		var peers = new PlayerIdentity[] { new(7, "Twin", ["steam-7"]), new(8, "Changed", ["steam-8", Key]) };
		var plan = WorldCharacterBinder.Resolve([Stored], peers);
		Assert.Equal(8UL, Assert.Single(plan.Claimed).PeerId);
		Assert.Empty(plan.Unclaimed);
		Assert.Empty(plan.Refusals);
	}

	[Fact]
	public void SameNameAloneIsNeverEnough()
	{
		var plan = WorldCharacterBinder.Resolve([Stored], [new(9, "Twin", ["steam-9"])]);
		Assert.Empty(plan.Claimed);
		Assert.Same(Stored, Assert.Single(plan.Unclaimed));
	}

	[Fact]
	public void DuplicateProofOrTwoLinkedRecordsCannotAssignByOrdering()
	{
		var twins = WorldCharacterBinder.Resolve([Stored], [new(7, "A", [Key]), new(8, "B", [Key])]);
		Assert.Empty(twins.Claimed);
		Assert.Same(Stored, Assert.Single(twins.Unclaimed));
		Assert.Single(twins.Refusals);
		var duplicate = WorldCharacterBinder.Resolve([Stored, Stored with { PlayerKey = "steam-7" }], [new(7, "A", ["steam-7", Key])]);
		Assert.Empty(duplicate.Claimed);
		Assert.Equal(2, duplicate.Unclaimed.Count);
		Assert.Equal(2, duplicate.Refusals.Count);
	}
}
