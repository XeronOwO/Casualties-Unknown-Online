using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Mapster;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Mapster configuration for the character-data surface (character-data-plan):
/// game types (Body/Limb/Skills — public fields) ↔ CharacterDataMsg. The
/// SaveSystem-aligned field set is complete, so mapping is configure-once and
/// new fields map automatically. Field names match modulo case (bloodVolume ↔
/// BloodVolume) — NameMatchingStrategy.Flexible covers that; Skills names are
/// genuinely different (STR → Strength), mapped explicitly. Call
/// <see cref="Configure"/> once at startup before any capture/restore.
/// </summary>
internal static class CharacterDataMapper
{
	public static void Configure()
	{
		TypeAdapterConfig.GlobalSettings.Default.NameMatchingStrategy(NameMatchingStrategy.Flexible);

		TypeAdapterConfig<Skills, CharacterSkillsMsg>.NewConfig()
			.Map(d => d.Strength, s => s.STR)
			.Map(d => d.Resistance, s => s.RES)
			.Map(d => d.Intelligence, s => s.INT)
			.Map(d => d.ExpStrength, s => s.expSTR)
			.Map(d => d.ExpResistance, s => s.expRES)
			.Map(d => d.ExpIntelligence, s => s.expINT);

		TypeAdapterConfig<CharacterSkillsMsg, Skills>.NewConfig()
			.Map(d => d.STR, s => s.Strength)
			.Map(d => d.RES, s => s.Resistance)
			.Map(d => d.INT, s => s.Intelligence)
			.Map(d => d.expSTR, s => s.ExpStrength)
			.Map(d => d.expRES, s => s.ExpResistance)
			.Map(d => d.expINT, s => s.ExpIntelligence);

		// Limb → CharacterLimbMsg is explicitly configured because Mapster's
		// dynamic mapping sees the UnityEngine.Component.GetComponents<T>()
		// generic method and tries to use it as the source for the new
		// CharacterLimbMsg.Components collection, which fails to compile
		// ("Method T[] GetComponents[T]() is a generic method definition").
		// Component state is deliberately NOT mapped here: the Game Adapter
		// captures/restores dynamic limb components through
		// LimbComponentStateCodec, and Index/IsHead/IsVital are assigned by
		// the character-data capture loop after the map.
		TypeAdapterConfig<Limb, CharacterLimbMsg>.NewConfig()
			.Map(d => d.BleedingStopped, s => LocalBleedingCare.Read(s))
			.Map(d => d.HasProsthetic, s => s.prostheticInfo.hasProsthetic)
			.Map(d => d.ProstheticItemId, s => string.IsNullOrEmpty(s.prostheticInfo.itemId) ? null : s.prostheticInfo.itemId)
			.Map(d => d.ProstheticForceChange, s => s.prostheticInfo.forceChange)
			.Map(d => d.ProstheticArmorChange, s => s.prostheticInfo.armorChange)
			.Map(d => d.ProstheticR, s => s.prostheticInfo.r)
			.Map(d => d.ProstheticG, s => s.prostheticInfo.g)
			.Map(d => d.ProstheticB, s => s.prostheticInfo.b)
			.Map(d => d.ProstheticMaxHoles, s => s.prostheticInfo.hasProsthetic ? (int?)s.prostheticInfo.maxHoles : null)
			.Map(d => d.ProstheticDestroyItem, s => s.prostheticInfo.hasProsthetic ? s.prostheticInfo.destroyItem : null)
			.Map(d => d.ProstheticAppearancePath, s => s.prostheticInfo.hasProsthetic ? s.prostheticInfo.appearancePath : null)
			.Ignore(d => d.Components)
			.Ignore(d => d.Index)
			.Ignore(d => d.IsHead)
			.Ignore(d => d.IsVital);

		// CharacterLimbMsg → Limb is explicit for a measured reason: Mapster's
		// convention map reads the live Limb's public fields as a source but does
		// not write them back as a destination, so a heal that answered applied
		// left the limb's skin where the damage put it (2026-11-28: the host's
		// abdomen read 63.926 after `/heal @a`, and four rows then found no free
		// slot in an empty bag). Every state field the wire carries is written by
		// name here; Index/IsHead/IsVital/Components stay out because the capture
		// loop and LimbComponentStateCodec own them.
		TypeAdapterConfig<CharacterLimbMsg, Limb>.NewConfig()
			.Map(d => d.skinHealth, s => s.SkinHealth)
			.Map(d => d.muscleHealth, s => s.MuscleHealth)
			.Map(d => d.bleedAmount, s => s.BleedAmount)
			.Map(d => d.pain, s => s.Pain)
			.Map(d => d.broken, s => s.Broken)
			.Map(d => d.dislocated, s => s.Dislocated)
			.Map(d => d.splinted, s => s.Splinted)
			.Map(d => d.infected, s => s.Infected)
			.Map(d => d.infectionAmount, s => s.InfectionAmount)
			.Map(d => d.dismembered, s => s.Dismembered)
			.Map(d => d.blockedBleeding, s => s.BlockedBleeding)
			.Map(d => d.shrapnel, s => s.Shrapnel)
			.Map(d => d.furBloodAmount, s => s.FurBloodAmount)
			.Map(d => d.bandageSlowAmount, s => s.BandageSlowAmount)
			.Map(d => d.skinHealAmount, s => s.SkinHealAmount)
			.Map(d => d.dislocationTimer, s => s.DislocationTimer)
			.Map(d => d.boneHealTimer, s => s.BoneHealTimer)
			.Ignore(d => d.prostheticInfo);
	}
}
