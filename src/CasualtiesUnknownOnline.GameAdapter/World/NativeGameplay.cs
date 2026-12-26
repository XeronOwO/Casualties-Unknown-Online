using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>The runtime has already selected an owner and checked permission. Never re-enter the console parser.</summary>
internal sealed class NativeGameplay(ILogger<NativeGameplay> log, WorldSummoner summoner, EntityPrefabCatalog entities) : INativeGameplay
{
	public bool IsItem(string name) => Item.GlobalItems?.ContainsKey(name) == true;

	public bool IsEntity(string name) => entities.TryFind(name, out _);

	public IReadOnlyList<string> Category(string category) =>
		ItemLootPool.pool.ContainsKey(category) ? [.. ItemLootPool.AllItemsFromPool(category).Select(entry => entry.Item1)] : [];

	public bool TryPlaceCategoryItem(string name, NetVector2 center)
	{
		var delta = Random.insideUnitCircle * 3f;
		var world = WorldGeneration.world;
		var grid = new WorldCoordinates((int)world.width, (int)world.height);
		var point = new NetVector2(center.X + delta.x, center.Y + delta.y);
		return summoner.TryPlaceCategoryItem(name, grid.TryCell(point, out _) ? point : center);
	}

	public IReadOnlyList<string> ArgumentWords(string name, int index)
	{
		if (!LocalTravel.Ready)
		{
			return [];
		}

		var command = ConsoleScript.SearchExact(name);
		return command is { custom: false } && command.argAutofill?.TryGetValue(index, out var words) == true ? words : [];
	}

	public int? MagazineCapacity(string prefab)
	{
		var source = Resources.Load<GameObject>(prefab);
		var ammo = source != null ? source.GetComponent<AmmoScript>() : null;
		return ammo != null && ammo.itemType == AmmoScript.AmmoItemType.Magazine ? ammo.maxRounds : null;
	}

	public int PlushieCount => Resources.Load<GameObject>("plushie")?.GetComponent<PlushScript>()?.possibleSprites.Length ?? 0;

	public bool TryApply(string name, IReadOnlyList<string> arguments)
	{
		if (name != "nukeplayerprefs" && !LocalTravel.Ready)
		{
			return false;
		}

		try
		{
			if (name == "timescale")
			{
				var speed = arguments[0] switch
				{
					"5" => PlayerCamera.SpeedType.Fast,
					"20" => PlayerCamera.SpeedType.SuperFast,
					_ => PlayerCamera.SpeedType.Normal,
				};
				using var manual = CallContext.Enter(CallContext.Origin.WorldTimeControl);
				PlayerCamera.main.SetTimeScale(speed);
				return true;
			}

			if (!CanApply(name, arguments))
			{
				return false;
			}

			ConsoleScript.CheckForConsole();
			var command = ConsoleScript.SearchExact(name);
			if (command is null || command.custom || command.name != name || command.action is null)
			{
				return false;
			}

			// The host returns the localized result to the issuer. No extra native line on a target.
			using var scope = CallContext.Enter(CallContext.Origin.NativeGameplayCommand);
			command.action([name, .. arguments]);
			return true;
		}
		catch (Exception exception)
		{
			log.LogWarning(exception, "Native command {Command} failed on the selected client.", name);
			return false;
		}
	}

	private static bool CanApply(string name, IReadOnlyList<string> args)
	{
		switch (name)
		{
			case "nukeplayerprefs":
				return args.Count == 0 || (args.Count == 1 && !string.IsNullOrWhiteSpace(args[0]));
			case "saveandquit":
				return WorldGeneration.world.biomeDepth < 9;
			case "dunemode":
				return !DuneMode.dune;
			case "explode":
			case "floodfill":
				return true;
			case "applylayermodifier":
				return int.TryParse(args[0], out var index) && (uint)index < LayerModifier.availableModifiers.Length;
			case "spawncharacter":
				var world = WorldGeneration.world;
				var grid = new WorldCoordinates((int)world.width, (int)world.height);
				return NativeGameplayPolicy.Point(args[1], out var point) && grid.TryCell(point, out _);
			case "locate":
				return ConsoleScript.FindObjectsWithName(args[0]).Count > 0;
			case "setbodyfield":
			case "setlimbfield":
				var type = name == "setbodyfield" ? typeof(Body) : typeof(Limb);
				var field = type.GetField(args[^2], BindingFlags.Public | BindingFlags.Instance);
				if (field is null || field.IsInitOnly || !field.FieldType.IsPrimitive)
				{
					return false;
				}

				var value = Convert.ChangeType(args[^1], field.FieldType, CultureInfo.InvariantCulture);
				return value is not char && (value is not float number || float.IsFinite(number))
					&& (value is not double real || double.IsFinite(real));
			default:
				return NativeGameplayPolicy.ValidOwnerAction(name, args);
		}
	}
}
