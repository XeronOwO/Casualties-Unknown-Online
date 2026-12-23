// eval declaration: layer-landing-replay
// declares: AcceptanceLandingReplay
// serves: layer-arrival-replay
using System;
using HarmonyLib;
using UnityEngine;

// Set only the host's generation input, once, before the normal baseline capture.
// Both peers still use their real generation, search callbacks and placement.
public static class AcceptanceLandingReplay
{
	static Harmony hooks;
	static UnityEngine.Random.State next;
	static bool armed;
	static string captured;
	static int searches, rows, samples;
	static int? boundary, x, row;
	static float? feet;
	static Func<int, int, float?> checkFloor;
	static object during;

	static Type Adapter(string name)
	{
		return Type.GetType("CasualtiesUnknownOnline.GameAdapter." + name + ", CasualtiesUnknownOnline.GameAdapter", true);
	}

	public static void Capture()
	{
		if (!armed) return;
		armed = false;
		if (!WorldGeneration.world || WorldGeneration.world.biomeDepth != 9) return;
		UnityEngine.Random.state = next;
		captured = (string)AccessTools.Method(Adapter("WorldGen.WorldGenRandomIsolation"), "StateHex").Invoke(null, null);
	}

	public static void Observe(ref Func<int, bool> clear, ref Func<int, int, float?> floor)
	{
		if (!WorldGeneration.world || WorldGeneration.world.biomeDepth != 9) return;
		searches++;
		var readClear = clear;
		var readFloor = floor;
		checkFloor = readFloor;
		clear = y => {
			rows++;
			var open = readClear(y);
			if (!open) boundary = y;
			return open;
		};
		floor = (column, y) => {
			samples++;
			var found = readFloor(column, y);
			if (column == 4 && y == 476) during = DescribeFloor(found);
			if (found.HasValue) { x = column; row = y; feet = found; }
			return found;
		};
	}

	// The failed seed's first supported center for the 1.6 x 5.2 party footprint.
	// Keep the real callback to repeat the identical query on the next driver read.
	static object DescribeFloor(float? answer)
	{
		var mask = LayerMask.GetMask("Ground");
		var origin = new Vector2(4, 476);
		var hit = Physics2D.Raycast(origin, Vector2.down, 2.6f + 1.05f, mask);
		var size = new Vector2(1.6f, 5.2f) + Vector2.one * 0.2f;
		var baseY = hit.point.y + 2.6f + 0.1f;
		var oldBox = Physics2D.OverlapBox(new Vector2(4, baseY + 0.02f), size, 0f, mask);
		var center = new Vector2(4, baseY + 0.025f);
		var box = Physics2D.OverlapBox(center, size, 0f, mask);
		var side = Vector2.right * (0.8f * 0.85f);
		var left = Physics2D.Raycast(center - side, Vector2.down, 2.6f + 0.1f + 0.2f, mask);
		var right = Physics2D.Raycast(center + side, Vector2.down, 2.6f + 0.1f + 0.2f, mask);
		return new {
			answer, frame = Time.frameCount, distance = hit.distance, normal = hit.normal.y, surface = hit.point.y,
			ground = Name(hit.collider), previousObstruction = Name(oldBox), obstruction = Name(box),
			supportLeft = Name(left.collider), supportRight = Name(right.collider),
			edge = PlayerCamera.main.body.col.edgeRadius, triggers = Physics2D.queriesHitTriggers,
			startInside = Physics2D.queriesStartInColliders
		};
	}

	static string Name(Collider2D collider)
	{
		return collider ? collider.name + "/" + collider.GetType().Name + "#" + collider.GetInstanceID() : "";
	}

	public static string Run(string mode, string state)
	{
		if (mode == "stop") {
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			armed = false;
			checkFloor = null;
			during = null;
		} else if (mode == "arm" || mode == "observe") {
			if (hooks != null || !WorldGeneration.world || WorldGeneration.world.biomeDepth != 8)
				return "{\"ok\":false,\"error\":\"expected-unarmed-depth-eight\"}";
			if (mode == "arm") {
				if (state.Length != 32 || !System.Text.RegularExpressions.Regex.IsMatch(state, "^[0-9A-Fa-f]+$"))
					return "{\"ok\":false,\"error\":\"invalid-generation-state\"}";
				var bytes = new byte[state.Length / 2];
				for (var i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(state.Substring(i * 2, 2), 16);
				next = (UnityEngine.Random.State)AccessTools.Method(Adapter("WorldGen.RandomStateSerializer"), "Deserialize").Invoke(null, new object[] { bytes });
			}
			captured = "";
			searches = rows = samples = 0;
			boundary = x = row = null;
			feet = null;
			hooks = new Harmony("cuo.acceptance.layer-landing-replay");
			var landing = Type.GetType("CasualtiesUnknownOnline.Runtime.GameAdapter.LayerLanding, CasualtiesUnknownOnline.Runtime", true);
			hooks.Patch(AccessTools.Method(landing, "Find"), prefix: new HarmonyMethod(typeof(AcceptanceLandingReplay).GetMethod("Observe")));
			if (mode == "arm") {
				hooks.Patch(AccessTools.Method(Adapter("World.WorldParamsService"), "CaptureAtBoundary"),
					prefix: new HarmonyMethod(typeof(AcceptanceLandingReplay).GetMethod("Capture")));
				armed = true;
			}
		} else if (mode != "read") {
			return "{\"ok\":false,\"error\":\"bad-mode\"}";
		}
		var after = mode == "read" && checkFloor != null ? DescribeFloor(checkFloor(4, 476)) : null;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, armed, captured, searches, rows, boundary, samples, x, row, feet, during, after });
	}
}
