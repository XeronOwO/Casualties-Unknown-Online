// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using Object = UnityEngine.Object;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkinSyncMod;

/// <summary>按 accessories.json 配置在角色各肢体上挂载、刷新并按角色隔离管理自定义配件。</summary>
public static class AccessoryAttacher
{
	private const float PIXELS_PER_UNIT = 8f;
	private const string ContainerName = SkinApplier.AccessoriesContainerPrefix;

	internal sealed class MountMeta
	{
		public GameObject Owner;
		public string SkinId;
		public string RequireSlot;
		public bool DesiredEnabled;
		public Body Body;
		public string MountLimb;
		public string SpriteBaseName;
		public GameObject PrimaryGo;
		public List<SecondaryRef> Secondaries;
	}

	internal sealed class SecondaryRef
	{
		public string MountLimb;
		public string SpriteBaseName;
		public GameObject Go;
	}

	private static readonly Dictionary<Body, Dictionary<string, MountMeta>> _byBody
		= new Dictionary<Body, Dictionary<string, MountMeta>>();

	/// <summary>清理目标角色的旧配件并按配置与覆盖参数重新挂载。</summary>
	public static void Apply(GameObject playerObj, IList<AccessoryConfigLoader.Entry> entries, Dictionary<string, Sprite> sprites, string skinId = null)
	{
		if (playerObj == null)
		{
			return;
		}

		var body = playerObj.GetComponentInChildren<Body>(true);
		if (body == null)
		{
			return;
		}

		var isRight = body.isRight;

		PruneDeadBodies();
		ClearExisting(body);
		_byBody.Remove(body);

		if (entries == null || entries.Count == 0)
		{
			return;
		}

		var bodyRenderer = body.GetComponentInChildren<SpriteRenderer>();
		var litMat = SkinApplier.GetSharedCleanLitMaterial(bodyRenderer);
		var bodyMounts = new Dictionary<string, MountMeta>(StringComparer.Ordinal);
		_byBody[body] = bodyMounts;

		foreach (var entry in entries)
		{
			if (entry == null || string.IsNullOrEmpty(entry.Id))
			{
				continue;
			}

			var limb = body.LimbByName(entry.Limb);
			if (limb == null)
			{
				SkinDiagnostics.Warn("missing accessory part");
				continue;
			}
			var sprite = ResolveAccessorySprite(sprites, entry.Sprite, entry.Limb, isRight);
			if (sprite == null)
			{
				SkinDiagnostics.Warn("missing accessory part");
				continue;
			}

			var effOffX = entry.OffX;
			var effOffY = entry.OffY;
			var effRot = entry.Rotation;
			var effZ = entry.ZOrder;
			var effEnabled = entry.Enabled;

			var ov = SkinAppearance.For(playerObj)?.GetAccessoryOverride(skinId, entry.Id);
			if (ov != null)
			{
				if (ov.Enabled.HasValue)
				{
					effEnabled = ov.Enabled.Value;
				}

				if (ov.OffX.HasValue)
				{
					effOffX = ov.OffX.Value;
				}

				if (ov.OffY.HasValue)
				{
					effOffY = ov.OffY.Value;
				}

				if (ov.Rotation.HasValue)
				{
					effRot = ov.Rotation.Value;
				}

				if (ov.ZOrder.HasValue)
				{
					effZ = ov.ZOrder.Value;
				}
			}

			var initialActive = ComputeEffectiveActive(body, effEnabled, entry.RequireWornSlot);
			var go = AttachOne(
				parent: limb.transform,
				name: ContainerName + "_" + entry.Id,
				sprite: sprite,
				offX: effOffX, offY: effOffY, rot: effRot,
				limbSr: limb.GetComponent<SpriteRenderer>(),
				zOffset: effZ,
				litMat: litMat);
			go.SetActive(initialActive);

			var meta = new MountMeta
			{
				Owner = playerObj,
				SkinId = skinId,
				RequireSlot = entry.RequireWornSlot,
				DesiredEnabled = effEnabled,
				Body = body,
				MountLimb = entry.Limb,
				SpriteBaseName = entry.Sprite,
				PrimaryGo = go,
			};
			bodyMounts[entry.Id] = meta;

			if (entry.SecondaryLimbs != null)
			{
				foreach (var sec in entry.SecondaryLimbs)
				{
					if (sec == null)
					{
						continue;
					}

					var secLimb = body.LimbByName(sec.Limb);
					if (secLimb == null)
					{
						SkinDiagnostics.Warn("missing accessory part");
						continue;
					}
					var secSprite = ResolveAccessorySprite(sprites, sec.Sprite, sec.Limb, isRight);
					if (secSprite == null)
					{
						SkinDiagnostics.Warn("missing accessory part");
						continue;
					}
					// 副件保留在目标副肢体节点下跟随动作旋转，显隐与主件同步。
					var secGo = AttachOne(
						parent: secLimb.transform,
						name: ContainerName + "_" + entry.Id + "__" + sec.Limb,
						sprite: secSprite,
						offX: sec.OffX, offY: sec.OffY, rot: sec.Rotation,
						limbSr: secLimb.GetComponent<SpriteRenderer>(),
						zOffset: sec.ZOrder,
						litMat: litMat);
					secGo.SetActive(initialActive);
					meta.Secondaries ??= new List<SecondaryRef>();

					meta.Secondaries.Add(new SecondaryRef
					{
						MountLimb = sec.Limb,
						SpriteBaseName = sec.Sprite,
						Go = secGo,
					});
				}
			}
		}
	}

	private static GameObject AttachOne(Transform parent, string name, Sprite sprite,
		int offX, int offY, float rot, SpriteRenderer limbSr, int zOffset,
		Material litMat)
	{
		var go = new GameObject(name);
		go.transform.SetParent(parent, worldPositionStays: false);
		go.transform.localPosition = new Vector3(offX / PIXELS_PER_UNIT, -offY / PIXELS_PER_UNIT, 0f);
		go.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
		go.transform.localScale = Vector3.one;

		var sr = go.AddComponent<SpriteRenderer>();
		sr.sprite = sprite;
		if (limbSr != null)
		{
			sr.sortingLayerID = limbSr.sortingLayerID;
			sr.sortingOrder = limbSr.sortingOrder + zOffset;
			sr.color = limbSr.color;
		}
		if (litMat != null)
		{
			sr.sharedMaterial = litMat;
		}

		SpriteShadowCaster.Ensure(go);
		return go;
	}

	/// <summary>在目标角色左右朝向翻转时更新其已挂载配件的侧向贴图。</summary>
	public static void RefreshSidedSprites(GameObject playerObj, Dictionary<string, Sprite> sprites, bool isRight)
	{
		if (playerObj == null || sprites == null)
		{
			return;
		}

		var body = playerObj.GetComponentInChildren<Body>(true);
		if (body == null || !_byBody.TryGetValue(body, out var bodyMounts))
		{
			return;
		}

		foreach (var kv in bodyMounts)
		{
			var meta = kv.Value;
			if (meta == null)
			{
				continue;
			}

			if (meta.PrimaryGo != null)
			{
				var sr = meta.PrimaryGo.GetComponent<SpriteRenderer>();
				if (sr != null)
				{
					var s = ResolveAccessorySprite(sprites, meta.SpriteBaseName, meta.MountLimb, isRight);
					if (s != null)
					{
						sr.sprite = s;
					}
				}
			}
			if (meta.Secondaries == null)
			{
				continue;
			}

			foreach (var sec in meta.Secondaries)
			{
				if (sec == null || sec.Go == null)
				{
					continue;
				}

				var secSr = sec.Go.GetComponent<SpriteRenderer>();
				if (secSr == null)
				{
					continue;
				}

				var s = ResolveAccessorySprite(sprites, sec.SpriteBaseName, sec.MountLimb, isRight);
				if (s != null)
				{
					secSr.sprite = s;
				}
			}
		}
	}

	internal static void EnforceWearableSlots(bool requireSlotActive)
	{
		PruneDeadBodies();
		foreach (var bodyKv in _byBody)
		{
			var body = bodyKv.Key;
			if (body == null)
			{
				continue;
			}

			foreach (var kv in bodyKv.Value)
			{
				var meta = kv.Value;
				if (meta == null)
				{
					continue;
				}

				var want = meta.DesiredEnabled;
				if (want && requireSlotActive && !string.IsNullOrEmpty(meta.RequireSlot))
				{
					want = body.GetWearableBySlotID(meta.RequireSlot) != null;
				}
				SetMountActive(meta, want);
			}
		}
	}

	private static bool ComputeEffectiveActive(Body body, bool desiredEnabled, string requireSlot)
	{
		if (!desiredEnabled)
		{
			return false;
		}

		if (AccessoryEnforcer.Active && !string.IsNullOrEmpty(requireSlot) && body != null)
		{
			return body.GetWearableBySlotID(requireSlot) != null;
		}
		return true;
	}

	private static void SetMountActive(MountMeta meta, bool active)
	{
		if (meta.PrimaryGo != null && meta.PrimaryGo.activeSelf != active)
		{
			meta.PrimaryGo.SetActive(active);
		}

		if (meta.Secondaries == null)
		{
			return;
		}

		for (var i = 0; i < meta.Secondaries.Count; i++)
		{
			var sec = meta.Secondaries[i];
			if (sec != null && sec.Go != null && sec.Go.activeSelf != active)
			{
				sec.Go.SetActive(active);
			}
		}
	}

	private static Sprite ResolveAccessorySprite(Dictionary<string, Sprite> sprites, string baseName, string limbName, bool isRight)
	{
		if (sprites == null || string.IsNullOrEmpty(baseName))
		{
			return null;
		}

		var side = '\0';
		if (!string.IsNullOrEmpty(limbName))
		{
			var last = limbName[limbName.Length - 1];
			if (last == 'F' || last == 'B')
			{
				side = last;
			}
		}
		return SkinApplier.ResolveSidedSprite(sprites, baseName, side, isRight);
	}

	internal static void PruneDeadBodies()
	{
		List<Body> dead = null;
		foreach (var kv in _byBody)
		{
			if (kv.Key == null)
			{
				(dead ??= new List<Body>()).Add(kv.Key);
			}
		}
		if (dead != null)
		{
			for (var i = 0; i < dead.Count; i++)
			{
				_byBody.Remove(dead[i]);
			}
		}

	}

	private static void ClearExisting(Body body)
	{
		foreach (var tf in body.GetComponentsInChildren<Transform>(true))
		{
			if (tf == null || tf.gameObject == null)
			{
				continue;
			}

			if (tf.name.StartsWith(ContainerName + "_", StringComparison.Ordinal))
			{
				Object.Destroy(tf.gameObject);
			}
		}
	}
}
