using CasualtiesUnknownOnline.GameAdapter.Items;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>The owner starts a motor when a real attack starts, even if it misses. Pose cooldowns are meaningless on clones.</summary>
internal sealed class DrillMotor : MonoBehaviour
{
	internal const string Definition = "heavydrill";

	private Item? _tool;
	private float _until;

	internal static void Started(Body body)
	{
		var tool = body.GetItem(body.handSlot);
		if (tool == null || tool.id != Definition) // Unity object — ==
		{
			return;
		}

		if (!body.TryGetComponent<DrillMotor>(out var motor))
		{
			motor = body.gameObject.AddComponent<DrillMotor>();
		}

		motor._tool = tool;
		// Native CustomItemBehaviour keeps the motor engaged for 0.1 seconds past the cooldown.
		motor._until = Time.time + body.attackCooldown + 0.1f;
	}

	internal static bool Running(Body body)
	{
		if (!body.TryGetComponent<DrillMotor>(out var motor) || motor._tool == null) // Unity object — ==
		{
			return false;
		}

		if (body.alive && body.conscious && !body.sleeping && Time.time < motor._until
			&& body.attackCooldown > -0.1f && body.GetItem(body.handSlot) == motor._tool)
		{
			return true;
		}

		motor._tool = null;
		return false;
	}

	/// <summary>Only the operator's active tool runs the native motor. All other held sources coast to a stop.</summary>
	internal static bool AllowNative(Item item)
	{
		var parent = item.transform.parent;
		if (parent == null || !parent.TryGetComponent<InventorySlot>(out var slot) || slot.body == null) // Unity objects — ==
		{
			return true;
		}

		if (PlayerCamera.main != null && slot.body == PlayerCamera.main.body && Running(slot.body)
			&& slot.body.GetItem(slot.body.handSlot) == item)
		{
			return true;
		}

		if (item.TryGetComponent<AudioSource>(out var source) && source.isPlaying)
		{
			Coast(source);
		}

		return false;
	}

	/// <summary>Own one source on the listener's clone. Inventory replacement must neither restart nor truncate it.</summary>
	internal static void Present(RemoteBodyDriver driver, bool running)
	{
		var source = driver.DrillSource;
		if (!running)
		{
			if (source != null && source.isPlaying) // Unity object — ==
			{
				Coast(source);
			}

			return;
		}

		if (source == null) // Unity object — ==
		{
			var prefab = ItemPrefabResolver.Load(Definition);
			if (prefab == null || !prefab.TryGetComponent<AudioSource>(out var native)) // Unity object — ==
			{
				return;
			}

			var emitter = new GameObject("DrillMotor");
			emitter.transform.SetParent(driver.transform, false);
			driver.DrillSource = source = emitter.AddComponent<AudioSource>();
			source.playOnAwake = false;
			source.clip = native.clip;
			source.loop = native.loop;
			source.outputAudioMixerGroup = native.outputAudioMixerGroup;
			source.spatialBlend = native.spatialBlend;
			source.minDistance = native.minDistance;
			source.maxDistance = native.maxDistance;
			source.dopplerLevel = native.dopplerLevel;
			source.rolloffMode = native.rolloffMode;
			if (native.rolloffMode == AudioRolloffMode.Custom)
			{
				source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, native.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
			}

			source.volume = 0f;
			source.pitch = 0.2f;
		}

		if (!source.isPlaying)
		{
			source.Play();
		}

		source.pitch = Mathf.MoveTowards(source.pitch, 1f, Time.deltaTime * 3f);
		source.volume = Mathf.MoveTowards(source.volume, 1f, Time.deltaTime * 3f);
	}

	private static void Coast(AudioSource source)
	{
		source.pitch = Mathf.MoveTowards(source.pitch, 0.2f, Time.deltaTime * 1.3f);
		source.volume = Mathf.MoveTowards(source.volume, 0f, Time.deltaTime * 1.3f);
		if (source.volume <= 0f)
		{
			source.Stop();
		}
	}
}
