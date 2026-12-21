using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Reserve each edge marker and its measured caption for this frame, in canvas units.</summary>
public sealed class OffScreenMarkerLayout
{
	private readonly List<Extent> _placed = [];

	public void Clear() => _placed.Clear();

	public (OffScreenArrowPlacement Arrow, OffScreenLabelPlacement Label) Reserve(
		OffScreenArrowPlacement anchor, float width, float height, float margin,
		float radius, float labelWidth, float labelHeight)
	{
		var vertical = anchor.Direction is OffScreenArrowDirection.Left or OffScreenArrowDirection.Right;
		var origin = vertical ? anchor.Y : anchor.X;
		var limit = (vertical ? height : width) - margin;
		var best = anchor;
		var caption = PlaceCaption(anchor);
		var extent = Measure(anchor, caption);
		if (_placed.Count > 0 && Overlaps(extent))
		{
			var closest = float.PositiveInfinity;
			// Only move along the edge, never rotate the bearing or move an in-world target.
			foreach (var other in _placed)
			{
				var half = vertical ? radius : Math.Max(radius, labelWidth * 0.5f);
				Try((vertical ? other.Top : other.Left) - half - 6f);
				Try((vertical ? other.Bottom : other.Right) + half + 6f);
				if (vertical)
				{
					Try(other.Top - half - labelHeight - 6f);
					Try(other.Bottom + half + labelHeight + 6f);
				}
			}

			void Try(float axis)
			{
				if (axis < margin || axis > limit || Math.Abs(origin - axis) >= closest)
				{
					return;
				}
				var arrow = vertical ? anchor with { Y = axis } : anchor with { X = axis };
				var label = PlaceCaption(arrow);
				var space = Measure(arrow, label);
				if (!Overlaps(space))
				{
					closest = Math.Abs(origin - axis);
					(best, caption, extent) = (arrow, label, space);
				}
			}
		}

		_placed.Add(extent);
		return (best, caption);

		OffScreenLabelPlacement PlaceCaption(OffScreenArrowPlacement arrow)
		{
			var gap = radius + (labelHeight * 0.5f);
			var below = arrow.Y + radius + labelHeight <= height - margin;
			return OffScreenLabelGeometry.Place(arrow.X, arrow.Y + (below ? gap : -gap),
				labelWidth, labelHeight, width, height, margin);
		}

		Extent Measure(OffScreenArrowPlacement arrow, OffScreenLabelPlacement label) =>
			new(Math.Min(arrow.X - radius, label.X - (labelWidth * 0.5f)),
				Math.Min(arrow.Y - radius, label.Y - (labelHeight * 0.5f)),
				Math.Max(arrow.X + radius, label.X + (labelWidth * 0.5f)),
				Math.Max(arrow.Y + radius, label.Y + (labelHeight * 0.5f)));
	}

	private bool Overlaps(Extent candidate)
	{
		foreach (var other in _placed)
		{
			if (candidate.Left < other.Right + 4f && candidate.Right + 4f > other.Left &&
				candidate.Top < other.Bottom + 4f && candidate.Bottom + 4f > other.Top)
			{
				return true;
			}
		}
		return false;
	}

	private readonly record struct Extent(float Left, float Top, float Right, float Bottom);
}
