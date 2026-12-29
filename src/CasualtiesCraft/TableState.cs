using System;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

internal sealed class TableState
{
	internal float Condition { get; private set; }
	internal bool Right { get; private set; } = true;
	internal ulong Patient { get; private set; }
	internal bool Removed { get; private set; }

	internal bool Reserve(ulong patient)
	{
		if (Removed || patient == 0 || Patient != 0)
		{
			return false;
		}
		Patient = patient;
		return true;
	}

	internal bool Release(ulong patient)
	{
		if (patient == 0 || Patient != patient)
		{
			return false;
		}
		Patient = 0;
		return true;
	}

	internal bool Dismantle(out float remaining)
	{
		remaining = 0;
		if (Removed || Patient != 0)
		{
			return false;
		}
		Removed = true;
		remaining = Math.Max(0, Condition - 0.2f);
		return true;
	}

	internal void Tick(float seconds)
	{
		if (!Removed && seconds > 0 && float.IsFinite(seconds))
		{
			Condition = Math.Max(0, Condition - seconds / 600f);
		}
	}

	internal static ModValue Encode(float condition, bool right) =>
		ModValue.Map(("sterility", ModValue.Number(condition)), ("right", ModValue.Boolean(right)));

	internal bool Restore(ModValue? value, ulong patient = 0)
	{
		if (value == null || !CraftScene.ReadNumber(value, "sterility", out var condition) || condition is < 0 or > 1
			|| !value.TryGetField("right", out var direction) || !direction.TryGetBoolean(out var right))
		{
			return false;
		}
		Condition = condition;
		Right = right;
		Patient = patient;
		return true;
	}
}
