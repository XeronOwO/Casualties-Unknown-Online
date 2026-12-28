using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>A remote snail has no Observer, physics, sound or camera effects. Its lifetime follows the target.</summary>
internal static class PursuerVisual
{
	private static SpriteRenderer? VisibleSource()
	{
		if (!RunChallenges.Enabled("immortalsnail"))
		{
			return null;
		}

		var observer = Observer.main;
		return observer != null && observer.isActiveAndEnabled
			&& observer.TryGetComponent<SpriteRenderer>(out var source) && source.enabled ? source : null;
	}

	internal static NetVector2? Capture()
	{
		var source = VisibleSource();
		if (source == null)
		{
			return null;
		}

		var point = source.transform.position;
		return new NetVector2(point.x, point.y);
	}

	internal static void Present(RemoteBodyDriver driver, PlayerEntity target, Vector2 body, float fraction)
	{
		var image = driver.Pursuer;
		if (target.Pursuer is not { } sample || VisibleSource() is not { } source)
		{
			if (image != null)
			{
				image.enabled = false;
			}

			return;
		}

		if (image == null)
		{
			var view = new GameObject("CUO Remote Pursuer") { layer = source.gameObject.layer };
			image = view.AddComponent<SpriteRenderer>();
			driver.Pursuer = image;
			image.sharedMaterial = source.sharedMaterial;
			image.sortingLayerID = source.sortingLayerID;
			image.sortingOrder = source.sortingOrder - 1;
			view.transform.localScale = source.transform.lossyScale;
		}

		var point = new Vector2(sample.X, sample.Y);
		if (target.PreviousPursuer is { } previous)
		{
			// The native catch moves the pursuer 75 units away instantly.
			var from = new Vector2(previous.X, previous.Y);
			if ((point - from).sqrMagnitude <= 4f)
			{
				point = Vector2.Lerp(from, point, fraction);
			}
		}

		var direction = body - point;
		var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
		image.transform.SetPositionAndRotation(new Vector3(point.x, point.y, source.transform.position.z),
			Quaternion.Euler(0f, 0f, angle));
		image.sprite = source.sprite;
		var color = source.color;
		color.a *= 0.42f;
		image.color = color;
		image.enabled = true;
	}
}
