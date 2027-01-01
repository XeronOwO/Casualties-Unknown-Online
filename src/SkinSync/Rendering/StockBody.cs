// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using Object = UnityEngine.Object;
using System.Collections.Generic;
using UnityEngine;

using static SkinSyncMod.SkinApplier;

using static SkinSyncMod.SkinApplierParts;
namespace SkinSyncMod;

internal static class StockBody
{
	private static bool NeedsStockRestore(Sprite current, Sprite stock)
	{
		if (stock == null)
		{
			return false;
		}

		if (current == null)
		{
			return true;
		}

		if (ReferenceEquals(current, stock))
		{
			return false;
		}

		if ((current.hideFlags & HideFlags.HideAndDontSave) != 0)
		{
			return true;
		}

		return current != stock;
	}

	internal static void SanitizeClonedBodyToStock(GameObject playerObj, int charType)
	{
		if (playerObj == null)
		{
			return;
		}

		foreach (var watcher in playerObj.GetComponentsInChildren<LimbDirWatcher>(true))
		{
			if (watcher == null)
			{
				continue;
			}

			watcher.enabled = false;
			Object.Destroy(watcher);
		}

		foreach (var vomit in playerObj.GetComponentsInChildren<BloodVomitWatcher>(true))
		{
			if (vomit == null)
			{
				continue;
			}

			vomit.MarkDisposed();
			Object.Destroy(vomit);
		}

		foreach (var tail in playerObj.GetComponentsInChildren<TailScript>(true))
		{
			if (tail == null)
			{
				continue;
			}

			foreach (var deform in tail.GetComponents<TailFlowDeform>())
			{
				if (deform == null)
				{
					continue;
				}

				deform.MarkDisposed();
				Object.Destroy(deform);
			}
			var tailSr = tail.GetComponent<SpriteRenderer>();
			if (tail.enabled && tailSr != null && !tailSr.enabled)
			{
				tailSr.enabled = true;
			}
		}

		// 清除克隆母版时可能残留且不再受存活 TailFlowDeform 托管的孤立尾巴网格子物体。
		var orphanMeshes = new List<GameObject>();
		foreach (var tf in playerObj.GetComponentsInChildren<Transform>(true))
		{
			if (tf != null && tf.name == "TailDeformMesh")
			{
				orphanMeshes.Add(tf.gameObject);
			}
		}
		foreach (var go in orphanMeshes)
		{
			if (go == null)
			{
				continue;
			}

			var mr = go.GetComponent<MeshRenderer>();
			if (mr != null)
			{
				mr.enabled = false;
			}

			Object.Destroy(go);
		}

		BloodAttacher.Restore(playerObj);
		AccessoryAttacher.Apply(playerObj, null, null, null);
		DestroyModContainers(playerObj);

		var body = playerObj.GetComponentInChildren<Body>(true);
		var resolvedType = charType >= 0 ? charType : (body != null ? body.charType : 0);
		var profile = Character.CharacterCatalog.ForCharType(resolvedType);
		if (profile == null)
		{
			return;
		}

		foreach (var limb in playerObj.GetComponentsInChildren<Limb>(true))
		{
			if (limb == null)
			{
				continue;
			}

			var sr = limb.GetComponent<SpriteRenderer>();
			if (sr == null)
			{
				continue;
			}

			var stock = ResolveLimbStockSprite(profile, limb, null);
			if (NeedsStockRestore(sr.sprite, stock))
			{
				sr.sprite = stock;
			}

			_originalLimbSprites.Remove(sr.GetInstanceID());
		}

		var tailStock = profile.Tail?.StockSprite;
		if (tailStock != null)
		{
			foreach (var tail in playerObj.GetComponentsInChildren<TailScript>(true))
			{
				if (tail == null)
				{
					continue;
				}

				var sr = tail.GetComponent<SpriteRenderer>();
				if (sr == null)
				{
					continue;
				}

				if (NeedsStockRestore(sr.sprite, tailStock))
				{
					sr.sprite = tailStock;
				}

				_originalTailSprites.Remove(sr.GetInstanceID());
			}
		}

		foreach (var face in playerObj.GetComponentsInChildren<FacialExpression>(true))
		{
			if (face == null)
			{
				continue;
			}

			SanitizeFaceToStock(face, profile);
			_originalFaces.Remove(face.GetInstanceID());
		}
	}

	private static void SanitizeFaceToStock(FacialExpression face, Character.CharacterProfile profile)
	{
		var dirty = false;

		var sHead = ResolveFaceStockSprite(profile, Character.PartKeyNames.DefaultHead, null);
		if (NeedsStockRestore(face.defaultHead, sHead)) { face.defaultHead = sHead; dirty = true; }

		var sMouth = ResolveFaceStockSprite(profile, Character.PartKeyNames.DefaultHeadMouth, null);
		if (NeedsStockRestore(face.defaultHeadMouth, sMouth)) { face.defaultHeadMouth = sMouth; dirty = true; }

		var sHalf = ResolveFaceStockSprite(profile, Character.PartKeyNames.DefaultHeadMouthHalf, null);
		if (NeedsStockRestore(face.defaultHeadMouthHalf, sHalf)) { face.defaultHeadMouthHalf = sHalf; dirty = true; }

		var sGone = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyesGone, null);
		if (NeedsStockRestore(face.eyesGone, sGone)) { face.eyesGone = sGone; dirty = true; }

		var sGoneHeal = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyesGoneHealed, null);
		if (NeedsStockRestore(face.eyesGoneHealed, sGoneHeal)) { face.eyesGoneHealed = sGoneHeal; dirty = true; }

		if (face.disfiguredHead != null)
		{
			for (var i = 0; i < face.disfiguredHead.Length; i++)
			{
				var s = ResolveFaceStockSprite(profile, Character.PartKeyNames.DisfiguredHead(i), null);
				if (NeedsStockRestore(face.disfiguredHead[i], s)) { face.disfiguredHead[i] = s; dirty = true; }
			}
		}
		if (face.disfiguredHeadHeal != null)
		{
			for (var i = 0; i < face.disfiguredHeadHeal.Length; i++)
			{
				var s = ResolveFaceStockSprite(profile, Character.PartKeyNames.DisfiguredHeadHeal(i), null);
				if (NeedsStockRestore(face.disfiguredHeadHeal[i], s)) { face.disfiguredHeadHeal[i] = s; dirty = true; }
			}
		}

		var liveEyes = face.eyeList;
		if (liveEyes != null)
		{
			for (var i = 0; i < liveEyes.Count; i++)
			{
				var eye = liveEyes[i];
				var eyeChanged = false;
				var sf = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyeFront(i), null);
				if (NeedsStockRestore(eye.front, sf)) { eye.front = sf; eyeChanged = true; }
				var sb = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyeBack(i), null);
				if (NeedsStockRestore(eye.back, sb)) { eye.back = sb; eyeChanged = true; }
				if (eyeChanged) { liveEyes[i] = eye; dirty = true; }
			}
		}

		if (face.head != null && sHead != null
			&& (dirty || (face.head.sprite != null && (face.head.sprite.hideFlags & HideFlags.HideAndDontSave) != 0)))
		{
			face.head.sprite = sHead;
		}
		var sEye0 = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyeFront(0), null);
		if (face.eyes != null && sEye0 != null
			&& (dirty || (face.eyes.sprite != null && (face.eyes.sprite.hideFlags & HideFlags.HideAndDontSave) != 0)))
		{
			face.eyes.sprite = sEye0;
		}
	}

	internal static void RestoreEyeList(FacialExpression face, Eye[] origEyes)
	{
		if (origEyes == null)
		{
			return;
		}

		var liveEyeList = face.eyeList;
		if (liveEyeList == null)
		{
			return;
		}

		var n = Mathf.Min(liveEyeList.Count, origEyes.Length);
		for (var i = 0; i < n; i++)
		{
			liveEyeList[i] = origEyes[i];
		}
	}
}
