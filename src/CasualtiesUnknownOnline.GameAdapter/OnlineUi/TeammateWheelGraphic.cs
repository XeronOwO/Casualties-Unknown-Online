using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>The pointer, the lit area and the rim timer share one annular sector per action.</summary>
internal sealed class TeammateWheelGraphic : MaskableGraphic
{
	private bool _packDisabled;
	private bool _medicalDisabled;
	private DragWheelPart _hover;
	private int _step;
	private byte _opacity;

	internal void SetOpacity(float alpha)
	{
		_opacity = (byte)Mathf.RoundToInt(255f * alpha);
		SetVerticesDirty();
	}

	private void LateUpdate()
	{
		// GlobalDark resets this position on every Update. World loot under an open
		// wheel must not cover a destination or claim to be the item being dragged.
		var ui = GlobalDark.main;
		if (ui != null && ui.tooltipRect != null && ui.tooltipRect.gameObject.activeInHierarchy)
		{
			ui.tooltipRect.position = new Vector3(-Screen.width, -Screen.height, 0);
		}
	}

	internal void Display(bool packDisabled, bool medicalDisabled, DragWheelPart hover, float progress)
	{
		var step = Mathf.RoundToInt(progress * 60f);
		if (_packDisabled == packDisabled && _medicalDisabled == medicalDisabled && _hover == hover && _step == step)
		{
			return;
		}

		_packDisabled = packDisabled;
		_medicalDisabled = medicalDisabled;
		_hover = hover;
		_step = step;
		SetVerticesDirty();
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		Sector(mesh, DragWheelPart.Backpack);
		Sector(mesh, DragWheelPart.Medical);
	}

	private void Sector(VertexHelper mesh, DragWheelPart part)
	{
		const float inner = DragWheelSelection.InnerRadius;
		const float outer = DragWheelSelection.OuterRadius;
		var (start, end) = DragWheelSelection.Arc(part);
		var disabled = part == DragWheelPart.Backpack ? _packDisabled : _medicalDisabled;
		var active = !disabled && _hover == part;
		var edge = disabled ? new Color32(175, 175, 175, 144) :
			active ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 200);
		var fill = disabled ? new Color32(4, 5, 6, _opacity) :
			active ? new Color32(65, 65, 65, _opacity) : new Color32(0, 0, 0, _opacity);
		// A transparent centre cannot have a solid disk or a second fill behind it.
		Arc(mesh, start, end, inner, outer, fill);
		Arc(mesh, start, end, inner, inner + 2, edge);
		Arc(mesh, start, end, outer - 2, outer, edge);
		Arc(mesh, start, start + 1.25f, inner + 2, outer - 2, edge);
		Arc(mesh, end - 1.25f, end, inner + 2, outer - 2, edge);
		if (active && _step > 0)
		{
			Arc(mesh, start + 1f, Mathf.Lerp(start + 1f, end - 1f, _step / 60f), outer - 10, outer - 2, edge);
		}

		// Small pixel silhouettes stay legible with either language and without a symbol font.
		var origin = new Vector2(part == DragWheelPart.Backpack ? -DragWheelSelection.ActionRadius : DragWheelSelection.ActionRadius, 15);
		var ink = disabled ? (Color)new Color32(182, 182, 182, 255) : Color.white;
		void Block(int x, int y, int w, int h, Color tint)
		{
			var p = origin + 2f * new Vector2(x, y);
			Quad(mesh, p, p + new Vector2(0, 2 * h), p + new Vector2(2 * w, 2 * h), p + new Vector2(2 * w, 0), tint);
		}

		if (part == DragWheelPart.Medical)
		{
			Block(-2, -6, 4, 12, ink);
			Block(-6, -2, 12, 4, ink);
		}
		else
		{
			fill.a = 255;
			Block(-3, 4, 6, 3, ink);
			Block(-2, 4, 4, 2, fill);
			Block(-5, -6, 10, 11, ink);
			Block(-6, -5, 12, 8, ink);
			Block(-4, -5, 8, 6, fill);
			Block(-3, -4, 6, 3, ink);
			Block(-3, 2, 6, 1, fill);
		}
	}

	private static void Arc(VertexHelper mesh, float start, float end, float inner, float outer, Color tint)
	{
		static Vector2 Unit(float degrees)
		{
			var radians = degrees * Mathf.Deg2Rad;
			return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
		}

		var count = Mathf.Max(1, Mathf.CeilToInt((end - start) / 3f));
		var last = Unit(start);
		for (var i = 1; i <= count; i++)
		{
			var next = Unit(Mathf.Lerp(start, end, (float)i / count));
			Quad(mesh, last * inner, next * inner, next * outer, last * outer, tint);
			last = next;
		}
	}

	private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
	{
		var first = mesh.currentVertCount;
		mesh.AddVert(a, color, Vector2.zero);
		mesh.AddVert(b, color, Vector2.zero);
		mesh.AddVert(c, color, Vector2.zero);
		mesh.AddVert(d, color, Vector2.zero);
		mesh.AddTriangle(first, first + 1, first + 2);
		mesh.AddTriangle(first, first + 2, first + 3);
	}
}
