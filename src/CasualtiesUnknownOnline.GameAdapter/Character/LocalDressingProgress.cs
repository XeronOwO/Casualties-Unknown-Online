using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>Per-limb, per-body total. Native clotting can spend a whole turn before the next character report.</summary>
internal sealed class LocalDressingProgress : MonoBehaviour
{
	private float _applied;

	internal static float Read(Limb limb) =>
		limb.TryGetComponent<LocalDressingProgress>(out var counter) ? counter._applied : 0f;

	internal static void Set(Limb limb, float applied)
	{
		if (!limb.TryGetComponent<LocalDressingProgress>(out var counter))
		{
			if (applied <= 0f)
			{
				return;
			}

			counter = limb.gameObject.AddComponent<LocalDressingProgress>();
		}

		counter._applied = applied;
	}
}
