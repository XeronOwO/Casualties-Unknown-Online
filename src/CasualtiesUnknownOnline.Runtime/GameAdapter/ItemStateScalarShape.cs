using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Data;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>What a scalar value's kind is, and, for a named set (a liquid id), the names it admits.</summary>
public sealed record ItemStateScalarShape(ItemStateValueKind Kind, IReadOnlyList<string>? Choices = null) : ItemStateShape
{
	// Completion and binding must narrow SNBT's long/double values to the same save-field types.
	internal static bool TryInt32(SnbtValue value, out int number)
	{
		if (value is SnbtInteger { Value: >= int.MinValue and <= int.MaxValue } integer)
		{
			number = (int)integer.Value;
			return true;
		}

		number = 0;
		return false;
	}

	internal static bool TryFloat(SnbtValue value, out float number, bool nonNegative = false)
	{
		if (value is SnbtFloat floating)
		{
			number = (float)floating.Value;
			return float.IsFinite(number) && (!nonNegative || floating.Value >= 0);
		}

		var valid = TryInt32(value, out var integer);
		number = integer;
		return valid && (!nonNegative || integer >= 0);
	}
}
