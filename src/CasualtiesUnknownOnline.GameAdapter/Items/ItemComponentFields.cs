using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>Cache the native save contract by component type. Never retain a scene object or its values.</summary>
internal sealed class ItemComponentFields
{
	private static readonly ConcurrentDictionary<Type, ItemComponentFields> Cache = new();
	private readonly (FieldInfo Field, int Kind)[] _fields;
	internal bool Included { get; }
	internal int Count => _fields.Length;

	internal static ItemComponentFields For(Type type) => Cache.GetOrAdd(type, static t => new ItemComponentFields(t));

	private ItemComponentFields(Type type)
	{
		Included = !typeof(WaterContainerItem).IsAssignableFrom(type) && (type.IsDefined(typeof(Saveable), false)
			|| typeof(CustomItemBehaviour).IsAssignableFrom(type) || type == typeof(GrapplingHook) || type == typeof(BoughtItem));
		if (!Included)
		{
			_fields = [];
			return;
		}

		var fields = new List<(FieldInfo, int)>();
		foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			if (field.IsInitOnly || (!field.IsPublic && !field.IsDefined(typeof(SerializeField), false)
				&& !(type == typeof(GrapplingHook) && field.Name is "fired" or "hookLatched" or "pulling")
				&& !(type == typeof(BoughtItem) && field.Name == nameof(BoughtItem.time))))
			{
				continue;
			}
			var kind = SaveableFieldKind.Of(field.FieldType);
			if (kind != SaveableFieldKind.Unsupported)
			{
				fields.Add((field, kind));
			}
		}
		_fields = [.. fields];
	}

	internal List<ComponentFieldMsg> Capture(object instance)
	{
		var result = new List<ComponentFieldMsg>(_fields.Length);
		foreach (var (field, kind) in _fields)
		{
			var value = field.GetValue(instance);
			var message = new ComponentFieldMsg { Name = field.Name, Kind = kind };
			switch (kind)
			{
				case SaveableFieldKind.Float:
					message.FloatValue = (float)value!;
					break;
				case SaveableFieldKind.Int:
				case SaveableFieldKind.Enum:
					message.IntValue = Convert.ToInt32(value);
					break;
				case SaveableFieldKind.Bool:
					message.BoolValue = (bool)value!;
					break;
				case SaveableFieldKind.String:
					message.StringValue = (string?)value ?? "";
					break;
				case SaveableFieldKind.FloatList:
					if (value is List<float> numbers)
					{
						message.FloatList = [.. numbers];
					}
					break;
				case SaveableFieldKind.StringList:
					if (value is List<string> list)
					{
						message.StringList.AddRange(list);
					}
					break;
			}
			result.Add(message);
		}
		return result;
	}

	internal void Restore(object instance, ComponentFieldMsg message)
	{
		foreach (var (field, kind) in _fields)
		{
			if (field.Name != message.Name || kind != message.Kind)
			{
				continue;
			}
			var value = kind switch
			{
				SaveableFieldKind.Float => message.FloatValue,
				SaveableFieldKind.Int => message.IntValue,
				SaveableFieldKind.Bool => message.BoolValue,
				SaveableFieldKind.String => message.StringValue,
				SaveableFieldKind.FloatList => new List<float>(message.FloatList),
				SaveableFieldKind.StringList => new List<string>(message.StringList),
				SaveableFieldKind.Enum => Enum.ToObject(field.FieldType, message.IntValue),
				_ => throw new InvalidOperationException(),
			};
			field.SetValue(instance, value);
			return;
		}
	}
}
