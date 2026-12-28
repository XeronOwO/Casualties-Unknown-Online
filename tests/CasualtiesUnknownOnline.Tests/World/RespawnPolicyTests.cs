using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The pure revive/respawn rules (RespawnPolicy): Permadeath / trader / next-level
/// gates and the respawn shaping flags (keep inventory/skills). The Unity-facing
/// RespawnCoordinator is a thin shell around this decision surface, so the
/// lifecycle rules are L0-locked without a running game.
/// </summary>
public class RespawnPolicyTests
{
	private static RespawnOptions DefaultRules() => new();

	private static CharacterDataMsg DeadSnapshot() => new()
	{
		OwnerSteamId = 2001,
		Health = new CharacterHealthMsg
		{
			Alive = false,
			Conscious = false,
			BrainHealth = 0f,
			BloodVolume = 20f,
			BloodOxygen = 30f,
		},
		Skills = new CharacterSkillsMsg { Strength = 5, Resistance = 4, Intelligence = 3, ExpStrength = 10f },
		Limbs =
		[
			new CharacterLimbMsg { Index = 0, SkinHealth = 40f, MuscleHealth = 60f },
		],
		Items =
		[
			new CharacterItemMsg { InstanceId = 42, ItemId = "medkit", SlotIndex = 0, Condition = 0.5f },
		],
		Position = new NetVector2Msg(10f, 20f),
	};

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void ReviveKeepsTheSameCharactersChallengeProgress(bool nextLayer)
	{
		var source = DeadSnapshot();
		source.Character = 2;
		var before = source.Health!;
		before.PermanentAddiction = true;
		before.OpiateTolerance = 49;
		before.OpiateAmount = 32;
		before.MindwipeScriptPresent = true;
		before.MindwipeScriptActive = true;
		before.EyeGone = true;
		before.EyeTimeHealed = 504;
		source.Limbs.Add(new CharacterLimbMsg
		{
			Index = 6,
			HasProsthetic = true,
			ProstheticItemId = "peglimb",
			ProstheticR = 0.45f,
		});

		var revived = nextLayer
			? RespawnPolicy.PrepareRespawn(source, keepInventory: false, keepSkills: true)
			: TraderRecruitPolicy.PrepareRevive(source);

		Assert.True(revived.Health!.PermanentAddiction);
		Assert.Equal(49, revived.Health.OpiateTolerance);
		Assert.Equal(32, revived.Health.OpiateAmount);
		Assert.True(revived.Health.MindwipeScriptPresent);
		Assert.True(revived.Health.MindwipeScriptActive);
		Assert.True(revived.Health.EyeGone);
		Assert.False(revived.Health.BothEyesGone);
		Assert.Equal(504, revived.Health.EyeTimeHealed);
		Assert.Equal(3, revived.Skills!.Intelligence);
		Assert.Equal(source.Character, revived.Character);
		Assert.True(revived.Limbs[1].HasProsthetic);
		Assert.Equal("peglimb", revived.Limbs[1].ProstheticItemId);
		Assert.Equal(0.45f, revived.Limbs[1].ProstheticR);
		Assert.NotSame(source.Limbs[1], revived.Limbs[1]);
		Assert.False(before.Alive);
		Assert.True(revived.Health.Alive);
	}

	[Fact]
	public void CanUseTraderRecruit_DisabledByPermadeath()
	{
		var rules = DefaultRules();
		rules.Permadeath = true;
		rules.ReviveFromTrader = true;

		Assert.False(RespawnPolicy.CanUseTraderRecruit(rules));
	}

	[Fact]
	public void CanUseTraderRecruit_DisabledByReviveFromTraderFlag()
	{
		var rules = DefaultRules();
		rules.ReviveFromTrader = false;

		Assert.False(RespawnPolicy.CanUseTraderRecruit(rules));
	}

	[Fact]
	public void CanUseTraderRecruit_AllowedByDefaults() =>
		Assert.True(RespawnPolicy.CanUseTraderRecruit(DefaultRules()));

	[Fact]
	public void CanAutoReviveOnNextLevel_DisabledByPermadeath()
	{
		var rules = DefaultRules();
		rules.Permadeath = true;
		rules.ReviveOnNextLevel = true;

		Assert.False(RespawnPolicy.CanAutoReviveOnNextLevel(rules));
	}

	[Fact]
	public void CanAutoReviveOnNextLevel_DisabledByFlag()
	{
		var rules = DefaultRules();
		rules.ReviveOnNextLevel = false;

		Assert.False(RespawnPolicy.CanAutoReviveOnNextLevel(rules));
	}

	[Fact]
	public void CanAutoReviveOnNextLevel_AllowedByDefaults() =>
		Assert.True(RespawnPolicy.CanAutoReviveOnNextLevel(DefaultRules()));

	[Fact]
	public void IsDead_TrueOnlyForNonAliveSnapshot()
	{
		Assert.True(RespawnPolicy.IsDead(DeadSnapshot()));

		var alive = DeadSnapshot();
		alive.Health!.Alive = true;
		Assert.False(RespawnPolicy.IsDead(alive));
		Assert.False(RespawnPolicy.IsDead(null));
	}

	[Fact]
	public void PrepareRespawn_KeepsInventoryAndSkillsByDefault()
	{
		var respawn = RespawnPolicy.PrepareRespawn(DeadSnapshot(), keepInventory: true, keepSkills: true);

		Assert.NotNull(respawn.Health);
		Assert.True(respawn.Health!.Alive);
		Assert.True(respawn.Health.Conscious);
		Assert.Single(respawn.Items);
		Assert.Equal("medkit", respawn.Items[0].ItemId);
		Assert.NotNull(respawn.Skills);
		Assert.Equal(5, respawn.Skills!.Strength);
		Assert.Null(respawn.Position); // respawn lands at the current world's spawn point, not the old layer
		Assert.True(respawn.Respawn); // and it says so: the receiver applies it even to a descent-preserved body
	}

	[Fact]
	public void PrepareRespawn_DropsInventoryWhenDisabled()
	{
		var respawn = RespawnPolicy.PrepareRespawn(DeadSnapshot(), keepInventory: false, keepSkills: true);

		Assert.Empty(respawn.Items);
		Assert.Equal(0, respawn.HandSlot);
		Assert.NotNull(respawn.Skills);
	}

	[Fact]
	public void PrepareRespawn_ResetsSkillsWhenDisabled()
	{
		var respawn = RespawnPolicy.PrepareRespawn(DeadSnapshot(), keepInventory: true, keepSkills: false);

		Assert.Single(respawn.Items);
		Assert.NotNull(respawn.Skills);
		Assert.Equal(0, respawn.Skills!.Strength);
		Assert.Equal(0, respawn.Skills.Resistance);
		Assert.Equal(0, respawn.Skills.Intelligence);
		Assert.Equal(0f, respawn.Skills.ExpStrength);
	}

	[Fact]
	public void PrepareRespawn_KeepsTheDeathCount()
	{
		// A revive is not a new character: the message this returns replaces the stored row, so a
		// dropped count would zero it on every death → revive cycle (2026-11-18 reading: the
		// continue's next-level respawn turned a stored 2 into 0 and the hand-over sent zero).
		var dead = DeadSnapshot();
		dead.Deaths = 2;

		var respawn = RespawnPolicy.PrepareRespawn(dead, keepInventory: true, keepSkills: true);

		Assert.Equal(2, respawn.Deaths);
	}
}
