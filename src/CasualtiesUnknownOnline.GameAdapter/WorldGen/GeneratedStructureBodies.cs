using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>
/// Keep dynamic Ground colliders created by the structure placer at their
/// native pose until entity placement has finished using them. Generation
/// yields across physics frames and each accepted candidate consumes random draws.
/// </summary>
internal static class GeneratedStructureBodies
{
	private static readonly Dictionary<Rigidbody2D, RigidbodyConstraints2D> _addedConstraints = [];
	private static bool _active;

	internal static void Begin(bool active)
	{
		Release();
		_active = active;
	}

	internal static void Hold(GameObject root)
	{
		if (!_active)
		{
			return;
		}

		var ground = LayerMask.NameToLayer("Ground");
		foreach (var collider in root.GetComponentsInChildren<Collider2D>(true))
		{
			var body = collider.attachedRigidbody;
			if (collider.gameObject.layer != ground || body == null || body.bodyType != RigidbodyType2D.Dynamic
				|| _addedConstraints.ContainsKey(body))
			{
				continue;
			}

			var added = RigidbodyConstraints2D.FreezeAll & ~body.constraints;
			if (added == RigidbodyConstraints2D.None)
			{
				continue;
			}

			_addedConstraints.Add(body, added);
			body.constraints |= added;
		}
	}

	internal static void Release()
	{
		_active = false;
		foreach (var entry in _addedConstraints)
		{
			if (entry.Key != null)
			{
				entry.Key.constraints &= ~entry.Value;
			}
		}

		_addedConstraints.Clear();
	}
}
