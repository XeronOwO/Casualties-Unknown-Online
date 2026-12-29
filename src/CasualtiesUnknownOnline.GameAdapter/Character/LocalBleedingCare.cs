using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>Only deliberate local reductions enter the counter. Passive decay and replicas never spend it.</summary>
internal sealed class LocalBleedingCare : MonoBehaviour
{
	private readonly Dictionary<int, float> _totals = [];
	private bool _pending;

	internal static bool Reduce(Body? body, int instance, float fraction)
	{
		if (body == null || !body.alive || fraction is not (> 0f and <= 1f) || CallContext.IsReplayedRemoteFact
			|| PlayerCamera.main == null || PlayerCamera.main.body != body)
		{
			return false;
		}
		foreach (var limb in body.limbs)
		{
			if (limb != null && limb.GetInstanceID() == instance && limb.body == body
				&& !limb.dismembered && float.IsFinite(limb.bleedAmount) && limb.bleedAmount > 0)
			{
				var before = limb.bleedAmount;
				limb.bleedAmount = Mathf.Clamp(before * (1 - fraction), 0, 100);
				return Record(limb, before);
			}
		}
		return false;
	}

	internal static bool Record(Limb limb, float before)
	{
		if (limb.bleedAmount >= before || !float.IsFinite(before) || limb.dismembered || limb.body == null
			|| PlayerCamera.main == null || limb.body != PlayerCamera.main.body || CallContext.IsReplayedRemoteFact)
		{
			return false;
		}
		var care = Get(limb.body);
		var id = limb.GetInstanceID();
		care._totals.TryGetValue(id, out var prior);
		care._totals[id] = prior + (before - limb.bleedAmount);
		care._pending = true;
		return true;
	}

	internal static float Read(Limb limb) =>
		limb.body != null && limb.body.TryGetComponent<LocalBleedingCare>(out var care)
			&& care._totals.TryGetValue(limb.GetInstanceID(), out var total) ? total : 0f;

	internal static void Restore(Limb limb, float total)
	{
		if (limb.body == null || total == 0 && !limb.body.TryGetComponent<LocalBleedingCare>(out _))
		{
			return;
		}
		var care = Get(limb.body);
		care._totals[limb.GetInstanceID()] = total;
		care._pending = false;
	}

	internal static bool TakePending(Body body)
	{
		if (!body.TryGetComponent<LocalBleedingCare>(out var care) || !care._pending)
		{
			return false;
		}
		care._pending = false;
		return true;
	}

	private static LocalBleedingCare Get(Body body) =>
		body.TryGetComponent<LocalBleedingCare>(out var care) ? care : body.gameObject.AddComponent<LocalBleedingCare>();
}
