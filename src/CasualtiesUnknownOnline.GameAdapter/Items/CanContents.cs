using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>Eating pairs each liquid ID with the dose at the same index, including repeated IDs.</summary>
internal static class CanContents
{
	private static readonly Lazy<Action<NonDescriptCan>> Initialize = new(() =>
		AccessTools.MethodDelegate<Action<NonDescriptCan>>(AccessTools.Method(typeof(NonDescriptCan), "Start")));

	// Run the native draw before publishing a newly created item. Unity's later
	// Start will bind the item again but will not draw a second set of contents.
	internal static void Start(NonDescriptCan can) => Initialize.Value(can);

	internal static bool Validate(List<ComponentFieldMsg> fields, out GrantRefusal? refusal)
	{
		List<string>? ids = null;
		float[]? doses = null;
		foreach (var field in fields)
		{
			if (field.Name == nameof(NonDescriptCan.liquidIds))
			{
				if (ids != null || field.Kind != SaveableFieldKind.StringList)
				{
					return Invalid(out refusal);
				}
				ids = field.StringList;
			}
			else if (field.Name == nameof(NonDescriptCan.liquidWeights))
			{
				if (doses != null || field.Kind != SaveableFieldKind.FloatList)
				{
					return Invalid(out refusal);
				}
				doses = field.FloatList;
			}
		}

		if (ids is not { Count: > 0 } || doses == null || ids.Count != doses.Length)
		{
			return Invalid(out refusal);
		}

		for (var i = 0; i < ids.Count; i++)
		{
			if (!float.IsFinite(doses[i]) || doses[i] <= 0f || string.IsNullOrEmpty(ids[i]))
			{
				return Invalid(out refusal);
			}
			if (!Liquids.Registry.TryGetValue(ids[i], out var liquid) || liquid.onDrink == null)
			{
				refusal = new GrantRefusal($"Unavailable liquid '{ids[i]}'.", "item.answer.unknown_liquid", ids[i]);
				return false;
			}
		}

		refusal = null;
		return true;
	}

	private static bool Invalid(out GrantRefusal? refusal)
	{
		refusal = new GrantRefusal("Invalid can contents.", "item.answer.can_contents");
		return false;
	}
}
