using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// The native console moves the player's root. Gravity, recoil and the
/// ragdoll must not move a second copy of that body between console ticks.
/// </summary>
internal static class NoClipFlight
{
	internal static bool Active => ConsoleScript.instance != null && ConsoleScript.instance.noClip
		&& PlayerCamera.main != null && PlayerCamera.main.body != null;

	internal static bool Owns(Body body) => Active && PlayerCamera.main.body == body;

	internal static void Set(Body body, ConsoleScript console, bool enabled)
	{
		console.noClip = enabled;
		console.noClipPos = body.transform.position;
		if (enabled)
		{
			body.StopClimbing();
			Freeze(body);
			return;
		}

		// An incapacitated passenger still belongs to the carrier. A free
		// ragdoll resumes limb physics where it is, with no stored impact.
		var free = !CarriedBodyDriver.IsCarrying(body);
		body.lastTimeStepVelocity = Vector2.zero;
		Restore(body.rb, body.transform, free);
		foreach (var limb in body.limbs)
		{
			Restore(limb.rb, limb.transform, free && !body.standing);
		}
	}

	internal static void Freeze(Body body)
	{
		body.lastTimeStepVelocity = Vector2.zero;
		Stop(body.rb);
		foreach (var limb in body.limbs)
		{
			Stop(limb.rb);
		}
	}

	internal static void AfterBodyUpdate(Body body)
	{
		if (!Owns(body) || CarriedBodyDriver.IsCarrying(body))
		{
			return;
		}

		// There is no floor in flight. Let the native recovery predicate
		// decide whether a conscious body is strong enough to stand.
		if (!body.standing && body.conscious && !body.sleeping)
		{
			body.Stand();
		}

		Freeze(body);
		body.transform.position = ConsoleScript.instance.noClipPos;
	}

	private static void Stop(Rigidbody2D rigidbody)
	{
		if (rigidbody.simulated)
		{
			rigidbody.simulated = false;
		}

		rigidbody.velocity = Vector2.zero;
		rigidbody.angularVelocity = 0f;
	}

	private static void Restore(Rigidbody2D rigidbody, Transform transform, bool simulate)
	{
		rigidbody.velocity = Vector2.zero;
		rigidbody.angularVelocity = 0f;
		if (simulate)
		{
			rigidbody.position = transform.position;
		}

		rigidbody.simulated = simulate;
	}
}
