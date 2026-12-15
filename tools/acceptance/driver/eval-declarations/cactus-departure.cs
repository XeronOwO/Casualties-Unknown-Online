// eval declaration: cactus-departure
// declares: AcceptanceCactusDeparture
// serves: cactus-contact
using System.Collections;
using UnityEngine;

public static class AcceptanceCactusDeparture
{
	public static void Arm(Body body, BuildingEntity cactus)
	{
		body.StartCoroutine(Leave(body, cactus, cactus.health, body.transform.position));
	}

	// Exit on the physics tick after native damage, before a slow external poll could allow another hit.
	private static IEnumerator Leave(Body body, BuildingEntity cactus, float health, Vector3 start)
	{
		var end = Time.realtimeSinceStartup + 6f;
		while (body != null && cactus != null && cactus.health >= health && Time.realtimeSinceStartup < end)
			yield return new WaitForFixedUpdate();
		if (body == null || cactus == null || cactus.health >= health || cactus.health <= 0f) yield break;
		body.transform.position = start;
		body.rb.position = start;
		body.SetVelocity(Vector2.zero);
		Physics2D.SyncTransforms();
	}
}
