using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>The runtime has already selected an owner and checked permission. Never re-enter the console parser.</summary>
internal sealed class NativeGameplay(ILogger<NativeGameplay> log, EntityPrefabCatalog entities) : INativeGameplay
{
	public bool IsItem(string name) => Item.GlobalItems?.ContainsKey(name) == true;

	public bool IsEntity(string name) => entities.TryFind(name, out _);

	public IReadOnlyList<string> Category(string category) =>
		ItemLootPool.pool.ContainsKey(category) ? [.. ItemLootPool.AllItemsFromPool(category).Select(entry => entry.Item1)] : [];

	public NetVector2 CategoryDropPoint(NetVector2 center)
	{
		var delta = Random.insideUnitCircle * 3f;
		var world = WorldGeneration.world;
		var grid = new WorldCoordinates((int)world.width, (int)world.height);
		var point = new NetVector2(center.X + delta.x, center.Y + delta.y);
		return grid.TryCell(point, out _) ? point : center;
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

	public string ModifierTitle(int index) => Locale.GetOther("layermodifier" + index.ToString(CultureInfo.InvariantCulture));

	public LayerModifierChange? PlanModifier(int index, bool enabled, ulong revision)
	{
		if (!LocalTravel.Ready || WorldGeneration.world.generatingWorld || (uint)index >= LayerModifier.availableModifiers.Length)
		{
			return null;
		}

		try
		{
			var world = WorldGeneration.world;
			if (enabled && index == 5)
			{
				if (world.biomeDepth == 8 || FluidManager.main == null)
				{
					return null;
				}

				// Let the native placement algorithm choose pools once. Keep the live grid untouched until commit.
				var manager = FluidManager.main;
				var original = manager.fluid;
				try
				{
					manager.fluid = (byte[,])original.Clone();
					world.PlaceLiquids(25f, 1, 600);
					return new(index, true, revision, Water: LayerFlood.Capture(original, manager.fluid));
				}
				finally
				{
					manager.fluid = original;
				}
			}
			if (enabled && index == LayerModifierDraw.Dry && LayerModifierApplyPatch.DuneKeepsLiquids(PlayerCamera.main.body.charType))
			{
				return null;
			}
			return new(index, enabled, revision, enabled && index is 11 or 18 ? Random.Range(1, int.MaxValue) : 0);
		}
		catch (Exception ex)
		{
			log.LogError(ex, "Could not prepare layer modifier {Index}.", index);
			return null;
		}
	}

	public bool TryReplayExplosion(IReadOnlyList<string> arguments)
	{
		if (!LocalTravel.Ready || WorldGeneration.world.generatingWorld
			|| !NativeGameplayPolicy.Point(arguments[0], out var point))
		{
			return false;
		}

		var world = WorldGeneration.world;
		if (!new WorldCoordinates((int)world.width, (int)world.height).TryCell(point, out _))
		{
			return false;
		}

		// The policy validates every optional argument before delivery.
		// Follow the retail /explode order and inherit omitted native defaults.
		var blast = new ExplosionParams { position = new Vector2(point.X, point.Y) };
		blast.muscleDamage = DamageRange(1, blast.muscleDamage);
		blast.skinDamage = DamageRange(2, blast.skinDamage);
		blast.skinDamageChance = Number(3, blast.skinDamageChance);
		blast.boneBreakChance = Number(4, blast.boneBreakChance);
		blast.dislocationChance = Number(5, blast.dislocationChance);
		blast.disfigureChance = Number(6, blast.disfigureChance);
		blast.bleedChance = Number(7, blast.bleedChance);
		blast.bleedAmount = DamageRange(8, blast.bleedAmount);
		// Index 9 controls structural damage on the host only.
		blast.range = Number(10, blast.range);
		blast.velocity = Number(11, blast.velocity);
		blast.shrapnelChance = Number(12, blast.shrapnelChance);
		if (arguments.Count > 13)
		{
			blast.sound = arguments[13];
		}

		using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
		TrapVisualReplay.ReplayExplosion(blast);
		return true;

		float Number(int index, float fallback) =>
			index < arguments.Count ? float.Parse(arguments[index], CultureInfo.InvariantCulture) : fallback;

		RangeF DamageRange(int index, RangeF fallback)
		{
			if (index >= arguments.Count)
			{
				return fallback;
			}

			var values = arguments[index].Split('-');
			return new RangeF(float.Parse(values[0], CultureInfo.InvariantCulture),
				float.Parse(values[1], CultureInfo.InvariantCulture));
		}
	}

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
			case "explode":
			case "floodfill":
				return true;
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
