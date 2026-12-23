using CasualtiesUnknownOnline.Runtime.GameAdapter;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

internal static class LayerArrival
{
	private static readonly AccessTools.FieldRef<Body, Vector2> StandingSize =
		AccessTools.FieldRefAccess<Body, Vector2>("origColSize");

	internal static void Place(ILogger log)
	{
		var world = WorldGeneration.world;
		var camera = PlayerCamera.main;
		if (world == null || camera == null || camera.body == null || world.biomeDepth is < 1 or >= 10
			|| world.biomeOverride != WorldGeneration.OverrideSceneType.None)
		{
			return;
		}

		var body = camera.body;
		var size = StandingSize(body);
		var footprint = size;
		var edge = body.col.edgeRadius;
		// Resolve the same entrance for every character, even before remote clones exist.
		for (var i = 0; i < CharacterIndex.Count; i++)
		{
			var prefab = Resources.Load<GameObject>(CharacterIndex.PrefabPath(i));
			var template = prefab == null ? null : prefab.GetComponentInChildren<Body>(true);
			// Body initializes col at runtime. An uninstantiated prefab only has the component.
			var box = template == null ? null : template.GetComponent<BoxCollider2D>();
			if (box != null)
			{
				footprint = Vector2.Max(footprint, box.size);
				edge = Mathf.Max(edge, box.edgeRadius);
			}
		}

		var mask = LayerMask.GetMask("Ground");
		var radius = footprint.x * 0.5f;
		var half = footprint.y * 0.5f;
		var landing = LayerLanding.Find((int)world.halfHeight,
			y => !Physics2D.OverlapBox(Vector2.up * y, footprint, 0f, mask), Floor);
		if (landing is not { } spot)
		{
			log.LogWarning("[LayerArrival] No supported entrance at depth {Depth}; retaining native placement.", world.biomeDepth);
			return;
		}

		var position = new Vector2(spot.X, LayerLanding.CenterY(spot.Feet, size.y * 0.5f, body.col.edgeRadius));
		var before = body.transform.position;
		body.rb.velocity = Vector2.zero;
		body.lastTimeStepVelocity = Vector2.zero;
		body.rb.position = position;
		body.transform.position = position;
		camera.transform.position = new Vector3(position.x, position.y, camera.transform.position.z);
		if (ConsoleScript.instance != null && ConsoleScript.instance.noClip)
		{
			ConsoleScript.instance.noClipPos = position;
		}

		log.LogInformation("[LayerArrival] depth={Depth}, character={Character}, native={Before}, standing={Footprint}, supported={After}.",
			world.biomeDepth, body.charType, before, footprint, position);

		float? Floor(int x, int row)
		{
			var origin = new Vector2(x, row);
			var hit = Physics2D.Raycast(origin, Vector2.down, half + 1.05f, mask);
			if (!hit || hit.distance < half - 0.05f || hit.normal.y < 0.9f)
			{
				return null;
			}

			var center = new Vector2(x, LayerLanding.CenterY(hit.point.y, half, edge));
			if (Physics2D.OverlapBox(center, footprint + Vector2.one * (2 * edge), 0f, mask))
			{
				return null;
			}

			var side = Vector2.right * (radius * 0.85f);
			return Physics2D.Raycast(center - side, Vector2.down, half + edge + 0.2f, mask)
				&& Physics2D.Raycast(center + side, Vector2.down, half + edge + 0.2f, mask) ? hit.point.y : null;
		}
	}
}
