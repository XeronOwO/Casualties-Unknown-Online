using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>The actor owns the bite site and personal consequences. Only the host chooses a trader's response.</summary>
internal static class TraderInteraction
{
	internal static Limb? SelectBiteSite(Body actor, TraderScript trader, TraderActionMsg request)
	{
		if (request.Action != TraderActionKind.Haggle || trader.character != 2)
		{
			return null;
		}

		var candidates = actor.limbs.Skip(3).Where(part => !part.dismembered).ToArray();
		if (candidates.Length == 0)
		{
			return null;
		}
		var limb = candidates[Random.Range(0, candidates.Length)];
		request.PlayerFlags |= TraderActionMsg.FlagBiteSite;
		if (limb.prostheticInfo.hasProsthetic)
		{
			request.PlayerFlags |= TraderActionMsg.FlagProstheticSite;
		}
		return limb;
	}

	internal static void Speak(TraderScript trader, TraderReaction result)
	{
		var line = result switch
		{
			TraderReaction.BargainWon => "traderhagglesuccess",
			TraderReaction.BargainLost => "traderhagglefail",
			TraderReaction.Bite => "traderbite",
			TraderReaction.HugPush or TraderReaction.HugRefused => "traderhugfail",
			TraderReaction.HugBonus or TraderReaction.HugAccepted => "traderhugsuccess",
			TraderReaction.Moved => "tradermove",
			TraderReaction.Stayed => "tradermovefail",
			_ => null,
		};
		if (line is not null)
		{
			trader.talker.Talk(Locale.GetCharacter(line, trader.character), null, false, false);
		}
		else if (result == TraderReaction.NoReply)
		{
			trader.talker.Talk("...", null, false, false);
		}
	}

	internal static void Apply(PlayerCamera camera, TraderScript trader, Limb? site, TraderReaction result)
	{
		var actor = camera.body;
		switch (result)
		{
			case TraderReaction.None:
				camera.PlayUISound(PlayerCamera.UISoundType.Deny, 1f);
				return;
			case TraderReaction.BargainWon:
				actor.skills.AddExp(2, 2.5f);
				break;
			case TraderReaction.Bite when site != null && !site.dismembered:
				site.muscleHealth -= Random.Range(25f, 40f);
				site.skinHealth -= Random.Range(12f, 20f);
				site.bleedAmount += Random.Range(6f, 12f);
				site.pain += Random.Range(37f, 55f);
				actor.adrenaline += 40f;
				actor.DoGoreSound();
				Sound.Play("eatFlesh", actor.transform.position, false, true, null, 1f, 1f, false, false);
				break;
			case TraderReaction.HugPush:
				actor.happiness -= 2.5f;
				actor.SetVelocity((actor.transform.position - trader.torso.transform.position).normalized * 3f);
				actor.Ragdoll();
				Sound.Play("BSSwing1", trader.transform.position, false, true, null, 1f, 1f, false, false);
				break;
			case TraderReaction.HugBonus:
			case TraderReaction.HugAccepted:
				if (result == TraderReaction.HugBonus)
				{
					actor.happiness += 2.5f;
				}
				Sound.Play("combine", trader.transform.position, false, true, null, 1f, 1f, false, false);
				break;
			case TraderReaction.Moved:
			case TraderReaction.Stayed:
				return;
		}
		camera.PlayUISound(PlayerCamera.UISoundType.MiniClick, 1f);
	}
}
