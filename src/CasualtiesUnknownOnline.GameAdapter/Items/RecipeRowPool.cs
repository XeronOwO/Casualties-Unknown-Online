using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Reuses native crafting result rows for the lifetime of the recipe-list
/// content object. The game's own refresh still chooses and binds every row.
/// </summary>
internal sealed class RecipeRowPool : MonoBehaviour
{
	private readonly Queue<GameObject> _inactiveRows = new();

	internal void ReturnRows(IEnumerable<GameObject>? rows)
	{
		if (rows == null)
		{
			return;
		}

		foreach (var row in rows)
		{
			if (row == null)
			{
				continue;
			}

			row.SetActive(false);
			_inactiveRows.Enqueue(row);
		}
	}

	internal GameObject? TakeRow()
	{
		while (_inactiveRows.Count > 0)
		{
			var row = _inactiveRows.Dequeue();
			if (row == null)
			{
				continue;
			}

			var button = row.GetComponent<Button>();
			if (button == null)
			{
				continue;
			}

			button.onClick.RemoveAllListeners();
			row.SetActive(true);
			row.transform.SetAsLastSibling();
			return row;
		}

		return null;
	}

	/// <summary>Signature intentionally matches the native factory call.</summary>
	internal static GameObject CreateOrReuse(string resourcePath, Transform parent)
	{
		if (resourcePath == "Special/RecipeBox" && parent != null
			&& parent.TryGetComponent<RecipeRowPool>(out var pool)
			&& pool.TakeRow() is { } row)
		{
			return row;
		}

		return Utils.Create(resourcePath, parent);
	}

	/// <summary>Reused rows already own the native tooltip component.</summary>
	internal static UITooltip GetOrAddTooltip(GameObject row) =>
		row.GetComponent<UITooltip>() ?? row.AddComponent<UITooltip>();
}
