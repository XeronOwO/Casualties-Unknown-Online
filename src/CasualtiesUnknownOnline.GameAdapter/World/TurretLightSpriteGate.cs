using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Prevent the native reload flicker until the triggering player's shot.</summary>
internal sealed class TurretLightSpriteGate : MonoBehaviour
{
	private SpriteRenderer? _lightSprite;

	private float _remaining;

	/// <summary>Start the warning-window override on a replayed turret.</summary>
	internal static void Begin(TurretScript turret, float delay)
	{
		if (turret.GetComponent<TurretLightSpriteGate>() != null) // Unity object — ==
		{
			return; // duplicate replay: one gate is enough
		}

		var gate = turret.gameObject.AddComponent<TurretLightSpriteGate>();
		gate._lightSprite = turret.lightSprite;
		gate._remaining = delay;
	}

	private void LateUpdate()
	{
		if (_remaining > 0f)
		{
			_remaining -= Time.deltaTime;
			if (_lightSprite != null) // Unity object — ==
			{
				_lightSprite.enabled = true;
			}
		}
		else
		{
			Destroy(this);
		}
	}
}
