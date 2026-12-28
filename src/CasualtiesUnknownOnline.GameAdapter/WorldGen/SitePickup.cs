using System.Linq;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

// ItemLock freezes motion, but leaves physics queries and sprite drawing
// active. Expose only the pickup meant for this view. Native Item.Update
// independently switches rigidbody simulation as chunks enter view.
internal sealed class SitePickup(Item item)
{
	internal Item Item { get; } = item;
	private readonly Collider2D[] _colliders = item.GetComponentsInChildren<Collider2D>().Where(c => c.enabled).ToArray();
	private readonly Renderer[] _renderers = item.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();

	internal void Expose(bool exposed)
	{
		foreach (var collider in _colliders)
		{
			if (collider != null)
			{
				collider.enabled = exposed;
			}
		}

		foreach (var renderer in _renderers)
		{
			if (renderer != null)
			{
				renderer.enabled = exposed;
			}
		}
	}
}
