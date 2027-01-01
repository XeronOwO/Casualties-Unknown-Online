// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using Object = UnityEngine.Object;
using System;
using System.Collections.Generic;
using UnityEngine;

using static SkinSyncMod.StockBody;

using static SkinSyncMod.SkinApplier;
namespace SkinSyncMod;

internal static class SkinApplierParts
{

	internal static readonly Dictionary<int, Sprite> _originalLimbSprites = new Dictionary<int, Sprite>();
	internal static readonly Dictionary<int, Sprite> _originalTailSprites = new Dictionary<int, Sprite>();
	internal static readonly Dictionary<int, FacialOriginal> _originalFaces = new Dictionary<int, FacialOriginal>();
	internal struct FacialOriginal
	{
		public Sprite DefaultHead;
		public Sprite DefaultHeadMouth;
		public Sprite DefaultHeadMouthHalf;
		public Sprite EyesGone;
		public Sprite EyesGoneHealed;
		public Sprite[] DisfiguredHead;
		public Sprite[] DisfiguredHeadHeal;
		public Eye[] Eyes;
	}

	internal static void ClearBaselineDictionaries()
	{
		_originalLimbSprites.Clear();
		_originalTailSprites.Clear();
		_originalFaces.Clear();
	}

	internal static void RestoreVanillaParts(GameObject playerObj)
	{
		foreach (var limb in playerObj.GetComponentsInChildren<Limb>(true))
		{
			var renderer = limb.GetComponent<SpriteRenderer>();
			if (renderer == null)
			{
				continue;
			}

			if (_originalLimbSprites.TryGetValue(renderer.GetInstanceID(), out var orig) && orig != null)
			{
				renderer.sprite = orig;
			}
		}

		foreach (var tail in playerObj.GetComponentsInChildren<TailScript>(true))
		{
			foreach (var deform in tail.GetComponents<TailFlowDeform>())
			{
				if (deform != null)
				{
					deform.MarkDisposed();
					Object.Destroy(deform);
				}
			}

			var renderer = tail.GetComponent<SpriteRenderer>();
			if (renderer != null && _originalTailSprites.TryGetValue(renderer.GetInstanceID(), out var orig) && orig != null)
			{
				renderer.sprite = orig;
			}
		}

		foreach (var face in playerObj.GetComponentsInChildren<FacialExpression>(true))
		{
			if (!_originalFaces.TryGetValue(face.GetInstanceID(), out var f))
			{
				continue;
			}

			face.defaultHead = f.DefaultHead;
			face.defaultHeadMouth = f.DefaultHeadMouth;
			face.defaultHeadMouthHalf = f.DefaultHeadMouthHalf;
			face.eyesGone = f.EyesGone;
			face.eyesGoneHealed = f.EyesGoneHealed;
			if (face.disfiguredHead != null && f.DisfiguredHead != null)
			{
				var n = Mathf.Min(face.disfiguredHead.Length, f.DisfiguredHead.Length);
				for (var i = 0; i < n; i++)
				{
					face.disfiguredHead[i] = f.DisfiguredHead[i];
				}
			}
			if (face.disfiguredHeadHeal != null && f.DisfiguredHeadHeal != null)
			{
				var n = Mathf.Min(face.disfiguredHeadHeal.Length, f.DisfiguredHeadHeal.Length);
				for (var i = 0; i < n; i++)
				{
					face.disfiguredHeadHeal[i] = f.DisfiguredHeadHeal[i];
				}
			}
			RestoreEyeList(face, f.Eyes);
			// 死亡或暂停期间 FacialExpression 不再每帧刷新渲染器，需立即回写实时贴图以防热重载销毁旧字典后残留悬空引用。
			if (face.head != null && f.DefaultHead != null)
			{
				face.head.sprite = f.DefaultHead;
			}

			if (face.eyes != null && f.Eyes != null && f.Eyes.Length > 0)
			{
				face.eyes.sprite = f.Eyes[0].front;
			}
		}
	}

	internal static bool ReplaceLimbSprite(Limb limb, Dictionary<string, Sprite> dict, bool isRight, int charType)
	{
		var renderer = limb.GetComponent<SpriteRenderer>();
		if (renderer == null)
		{
			return false;
		}

		var id = renderer.GetInstanceID();
		if (!_originalLimbSprites.ContainsKey(id))
		{
			var profile = Character.CharacterCatalog.ForCharType(charType);
			var baseline = ResolveLimbStockSprite(profile, limb, renderer.sprite);
			if (baseline != null)
			{
				_originalLimbSprites[id] = baseline;
			}
		}
		if (renderer.sprite == null && !_originalLimbSprites.TryGetValue(id, out _))
		{
			return false;
		}

		var reference = _originalLimbSprites.TryGetValue(id, out var orig) ? orig : renderer.sprite;
		var baseSprite = reference?.name ?? string.Empty;
		var limbName = limb.gameObject.name ?? string.Empty;
		var lastChar = limbName.Length > 0 ? limbName[limbName.Length - 1] : '\0';
		var side = (lastChar == 'F' || lastChar == 'B') ? lastChar : '\0';

		var outcome = Resolve.SkinResolver.ResolveByName(baseSprite, dict, charType, side, isRight, limbName);
		renderer.sprite = outcome.Hit ? outcome.Sprite : reference;
		return outcome.Hit;
	}

	internal static Sprite ResolveLimbStockSprite(Character.CharacterProfile profile, Limb limb, Sprite fallback)
	{
		if (profile != null && limb != null && !string.IsNullOrEmpty(limb.gameObject.name)
			&& profile.Limbs.TryGetValue(limb.gameObject.name, out var binding)
			&& binding != null && binding.StockSprite != null)
		{
			return binding.StockSprite;
		}
		return fallback;
	}

	internal static Sprite ResolveFaceStockSprite(Character.CharacterProfile profile, string partKey, Sprite fallback)
	{
		if (profile != null && partKey != null
			&& profile.Faces.TryGetValue(partKey, out var binding)
			&& binding != null && binding.StockSprite != null)
		{
			return binding.StockSprite;
		}
		return fallback;
	}

	internal static void ReplaceTailSprite(TailScript tail, Dictionary<string, Sprite> dict, bool isRight, int charType)
	{
		var renderer = tail.GetComponent<SpriteRenderer>();
		if (renderer == null)
		{
			return;
		}

		var id = renderer.GetInstanceID();
		if (!_originalTailSprites.ContainsKey(id))
		{
			var profile = Character.CharacterCatalog.ForCharType(charType);
			var baseline = profile?.Tail?.StockSprite != null ? profile.Tail.StockSprite : renderer.sprite;
			if (baseline != null)
			{
				_originalTailSprites[id] = baseline;
			}
		}
		var reference = _originalTailSprites.TryGetValue(id, out var orig) ? orig : renderer.sprite;
		if (reference == null)
		{
			return;
		}

		var outcome = Resolve.SkinResolver.ResolveByName(reference.name, dict, charType, '\0', isRight, Character.PartKeyNames.Tail);
		renderer.sprite = outcome.Hit ? outcome.Sprite : reference;
	}

	internal static void ReplaceFacialExpressionSprites(FacialExpression face, Dictionary<string, Sprite> dict, bool isRight, int charType)
	{
		var liveEyeList = face.eyeList;

		var id = face.GetInstanceID();
		if (!_originalFaces.TryGetValue(id, out var orig))
		{
			orig = CaptureFacialBaseline(face, liveEyeList, charType);
			_originalFaces[id] = orig;
		}

		face.defaultHead = GetReplacement(orig.DefaultHead, dict, isRight, charType);
		face.defaultHeadMouth = GetReplacement(orig.DefaultHeadMouth, dict, isRight, charType);
		face.defaultHeadMouthHalf = GetReplacement(orig.DefaultHeadMouthHalf, dict, isRight, charType);
		face.eyesGone = GetReplacement(orig.EyesGone, dict, isRight, charType);
		face.eyesGoneHealed = GetReplacement(orig.EyesGoneHealed, dict, isRight, charType);

		if (face.disfiguredHead != null && orig.DisfiguredHead != null)
		{
			var dhCount = Mathf.Min(face.disfiguredHead.Length, orig.DisfiguredHead.Length);
			for (var i = 0; i < dhCount; i++)
			{
				face.disfiguredHead[i] = GetReplacement(orig.DisfiguredHead[i], dict, isRight, charType);
			}
		}
		if (face.disfiguredHeadHeal != null && orig.DisfiguredHeadHeal != null)
		{
			var dhhCount = Mathf.Min(face.disfiguredHeadHeal.Length, orig.DisfiguredHeadHeal.Length);
			for (var i = 0; i < dhhCount; i++)
			{
				face.disfiguredHeadHeal[i] = GetReplacement(orig.DisfiguredHeadHeal[i], dict, isRight, charType);
			}
		}
		if (liveEyeList != null && orig.Eyes != null)
		{
			var eyeCount = Mathf.Min(liveEyeList.Count, orig.Eyes.Length);
			for (var i = 0; i < eyeCount; i++)
			{
				var eye = orig.Eyes[i];
				eye.front = GetReplacement(eye.front, dict, isRight, charType);
				eye.back = GetReplacement(eye.back, dict, isRight, charType);
				liveEyeList[i] = eye;
			}
		}

	}

	private static FacialOriginal CaptureFacialBaseline(FacialExpression face, List<Eye> liveEyeList, int charType)
	{
		var profile = Character.CharacterCatalog.ForCharType(charType);
		var dh = (Sprite[])(face.disfiguredHead?.Clone() ?? Array.Empty<Sprite>());
		for (var i = 0; i < dh.Length; i++)
		{
			dh[i] = ResolveFaceStockSprite(profile, Character.PartKeyNames.DisfiguredHead(i), dh[i]);
		}

		var dhh = (Sprite[])(face.disfiguredHeadHeal?.Clone() ?? Array.Empty<Sprite>());
		for (var i = 0; i < dhh.Length; i++)
		{
			dhh[i] = ResolveFaceStockSprite(profile, Character.PartKeyNames.DisfiguredHeadHeal(i), dhh[i]);
		}

		var eyes = liveEyeList != null ? liveEyeList.ToArray() : Array.Empty<Eye>();
		for (var i = 0; i < eyes.Length; i++)
		{
			var eye = eyes[i];
			eye.front = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyeFront(i), eye.front);
			eye.back = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyeBack(i), eye.back);
			eyes[i] = eye;
		}

		return new FacialOriginal
		{
			DefaultHead = ResolveFaceStockSprite(profile, Character.PartKeyNames.DefaultHead, face.defaultHead),
			DefaultHeadMouth = ResolveFaceStockSprite(profile, Character.PartKeyNames.DefaultHeadMouth, face.defaultHeadMouth),
			DefaultHeadMouthHalf = ResolveFaceStockSprite(profile, Character.PartKeyNames.DefaultHeadMouthHalf, face.defaultHeadMouthHalf),
			EyesGone = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyesGone, face.eyesGone),
			EyesGoneHealed = ResolveFaceStockSprite(profile, Character.PartKeyNames.EyesGoneHealed, face.eyesGoneHealed),
			DisfiguredHead = dh,
			DisfiguredHeadHeal = dhh,
			Eyes = eyes,
		};
	}

	private static Sprite GetReplacement(Sprite original, Dictionary<string, Sprite> dict, bool isRight, int charType)
	{
		if (original == null)
		{
			return null;
		}

		var outcome = Resolve.SkinResolver.ResolveByName(original.name, dict, charType, '\0', isRight);
		return outcome.Hit ? outcome.Sprite : original;
	}

	internal static void EnsureWingsAttached(GameObject playerObj, Dictionary<string, Sprite> dict, WingsConfigLoader.Config cfg)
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

		var upTorsoTf = FindLimbTransform(body, "UpTorso");
		var parent = upTorsoTf != null ? upTorsoTf : body.transform;

		var existing = parent.Find(WingsContainerName);
		if (existing != null)
		{
			Object.Destroy(existing.gameObject);
		}

		var wingUL = dict.TryGetValue("wingUL", out var ul) ? ul : null;
		var wingUR = dict.TryGetValue("wingUR", out var ur) ? ur : null;
		var wingDL = dict.TryGetValue("wingDL", out var dl) ? dl : null;
		var wingDR = dict.TryGetValue("wingDR", out var dr) ? dr : null;
		if (wingUL == null && wingUR == null && wingDL == null && wingDR == null)
		{
			return;
		}

		var container = new GameObject(WingsContainerName);
		container.transform.SetParent(parent, worldPositionStays: false);
		container.transform.localPosition = Vector3.zero;
		container.transform.localScale = Vector3.one;

		var bodyRenderer = body.GetComponentInChildren<SpriteRenderer>();
		var sortLayer = bodyRenderer != null ? bodyRenderer.sortingLayerID : 0;
		var litMat = GetSharedCleanLitMaterial(bodyRenderer);

		GameObject upL = null;
		GameObject upR = null;
		var leftUpperHalfPx = wingUL != null ? wingUL.rect.height * 0.5f : 16f;
		var rightUpperHalfPx = wingUR != null ? wingUR.rect.height * 0.5f : 16f;
		if (wingUL != null)
		{
			upL = AttachWing(container.transform, "WingUL", wingUL, cfg.WingUL, sortLayer, isLeft: true, parentedToUpper: false, upperHalfPx: 0f, litMat: litMat);
		}

		if (wingUR != null)
		{
			upR = AttachWing(container.transform, "WingUR", wingUR, cfg.WingUR, sortLayer, isLeft: false, parentedToUpper: false, upperHalfPx: 0f, litMat: litMat);
		}

		if (wingDL != null && upL != null)
		{
			AttachWing(upL.transform, "WingDL", wingDL, cfg.WingDL, sortLayer, isLeft: true, parentedToUpper: true, upperHalfPx: leftUpperHalfPx, litMat: litMat);
		}
		else if (wingDL != null)
		{
			AttachWing(container.transform, "WingDL", wingDL, cfg.WingDL, sortLayer, isLeft: true, parentedToUpper: false, upperHalfPx: 0f, litMat: litMat);
		}

		if (wingDR != null && upR != null)
		{
			AttachWing(upR.transform, "WingDR", wingDR, cfg.WingDR, sortLayer, isLeft: false, parentedToUpper: true, upperHalfPx: rightUpperHalfPx, litMat: litMat);
		}
		else if (wingDR != null)
		{
			AttachWing(container.transform, "WingDR", wingDR, cfg.WingDR, sortLayer, isLeft: false, parentedToUpper: false, upperHalfPx: 0f, litMat: litMat);
		}
	}

	private static Transform FindLimbTransform(Body body, string limbName)
	{
		foreach (var tf in body.GetComponentsInChildren<Transform>(true))
		{
			if (tf.name == limbName)
			{
				return tf;
			}

			if (tf.name.EndsWith(limbName, StringComparison.OrdinalIgnoreCase))
			{
				return tf;
			}
		}
		foreach (var sr in body.GetComponentsInChildren<SpriteRenderer>(true))
		{
			if (sr != null && sr.sprite != null && sr.sprite.name.Contains(limbName))
			{
				return sr.transform;
			}
		}
		return null;
	}

	private static GameObject AttachWing(Transform parent, string name, Sprite sprite, WingsConfigLoader.Piece piece,
		int sortLayer, bool isLeft, bool parentedToUpper, float upperHalfPx, Material litMat)
	{
		var go = new GameObject(name);
		go.transform.SetParent(parent, worldPositionStays: false);
		var localPxX = parentedToUpper ? piece.X : (piece.X - UPTORSO_OFFSET_X);
		var localPxY = parentedToUpper ? piece.Y : (piece.Y - UPTORSO_OFFSET_Y);
		var lx = localPxX / PIXELS_PER_UNIT;
		var ly = -localPxY / PIXELS_PER_UNIT;
		if (parentedToUpper)
		{
			ly += -upperHalfPx / PIXELS_PER_UNIT;
		}

		go.transform.localPosition = new Vector3(lx, ly, 0f);
		go.transform.localScale = Vector3.one;

		var sr = go.AddComponent<SpriteRenderer>();
		sr.sprite = sprite;
		sr.sortingLayerID = sortLayer;
		sr.sortingOrder = piece.ZOrder;
		if (litMat != null)
		{
			sr.sharedMaterial = litMat;
		}

		var script = go.AddComponent<WingScript>();
		script.isLeft = isLeft;
		script.isLowerWing = parentedToUpper;
		script.baseAngleDeg = -piece.Rotation;
		SpriteShadowCaster.Ensure(go);
		return go;
	}
}
