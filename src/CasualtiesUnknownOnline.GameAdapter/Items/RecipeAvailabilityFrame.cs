using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>Follows one native recipe row for its lifetime. The game owns layout, input and list rebuilding.</summary>
internal sealed class RecipeAvailabilityFrame : MonoBehaviour
{
	private const float CheckInterval = 0.25f;
	private Recipe _recipe = null!;
	private Image _frame = null!;
	private TextMeshProUGUI _name = null!;
	private float _nextCheck;
	private bool _ready;

	internal static void Bind(GameObject row, Recipe recipe)
	{
		var frame = row.GetComponent<Image>();
		var name = row.transform.childCount > 0 ? row.transform.GetChild(0).GetComponent<TextMeshProUGUI>() : null;
		if (frame == null || name == null || recipe == null)
		{
			return;
		}

		var view = row.GetComponent<RecipeAvailabilityFrame>() ?? row.AddComponent<RecipeAvailabilityFrame>();
		view._recipe = recipe;
		view._frame = frame;
		view._name = name;
		view._ready = frame.color == Tint(PlayerCamera.clearerRecipes, true);
		// Spread native inventory and nearby ground queries across the interval.
		view._nextCheck = Time.unscaledTime + (1 + recipe.index % 8) * (CheckInterval / 8);
	}

	private void Update()
	{
		var now = Time.unscaledTime;
		if (now < _nextCheck)
		{
			return;
		}
		_nextCheck = now + CheckInterval;
		var camera = PlayerCamera.main;
		if (!camera || !camera.body || !camera.craftingPanel || !camera.craftingPanel.activeInHierarchy || !_frame || !_name)
		{
			return;
		}

		var selected = camera.selectedRecipe == _recipe.index;
		if (!selected && (_frame.canvasRenderer.cull || OutsideViewport(camera.recipeScrollRect)))
		{
			return;
		}

		var (recipe, ready) = Evaluate(_recipe);
		var label = recipe.fullName;
		var labelChanged = _name.text != label;
		if (labelChanged)
		{
			_name.text = label;
		}
		if ((labelChanged || ready || _ready) && TryGetComponent<UITooltip>(out var tip))
		{
			tip.tipDesc = recipe.description;
		}
		var tint = Tint(PlayerCamera.clearerRecipes, ready);
		if (_frame.color != tint || _name.color != tint)
		{
			_frame.color = tint;
			_name.color = tint;
		}
		if (selected && (labelChanged || _ready != ready || PartialMatchChanged(camera)))
		{
			camera.RefreshCurrentlySelectedRecipe();
		}
		_ready = ready;
	}

	// Give optional crafting extensions the same presentation-only hook as the native list projection.
	private static (Recipe Recipe, bool Ready) Evaluate(Recipe recipe) => (recipe, recipe.GetItemsForRecipe() != null);

	// A stencil mask can hide rows without setting CanvasRenderer.cull. Compare
	// the row bounds against the viewport in the native vertical scroll view.
	private bool OutsideViewport(ScrollRect scroll)
	{
		if (!scroll || !scroll.viewport)
		{
			return false;
		}
		var view = scroll.viewport;
		var row = _frame.rectTransform;
		var bounds = row.rect;
		var bottom = view.InverseTransformPoint(row.TransformPoint(new Vector3(0f, bounds.yMin))).y;
		var top = view.InverseTransformPoint(row.TransformPoint(new Vector3(0f, bounds.yMax))).y;
		return top <= view.rect.yMin || bottom >= view.rect.yMax;
	}

	private bool PartialMatchChanged(PlayerCamera camera)
	{
		// The selected checklist can change even when one ingredient is still missing.
		var panel = camera.craftingPanel.transform;
		var detail = panel.childCount > 8 ? panel.GetChild(8).GetComponent<TextMeshProUGUI>() : null;
		return detail != null && detail.text != camera.IngredientTextForRecipe(_recipe);
	}

	internal static Color Tint(bool contrast, bool ready) => contrast
		? ready ? new Color(0.5f, 1f, 0.5f) : new Color(0.5f, 0f, 0f)
		: ready ? Color.white : new Color(0.3f, 0.3f, 0.3f);
}
