using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameState.Domains.World;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>
/// Unity can call Start after the generator yields. Reserve the native draw during
/// creation, before physics or a player's actions can move an object. Weak keys let
/// destroyed copies disappear even when Start never ran.
/// </summary>
internal static class SeededObjectStarts
{
	private sealed record Draw(int Seed);
	private static readonly ConditionalWeakTable<Component, Draw> Pending = new();
	private static readonly Dictionary<(int Stream, int X, int Y), uint> Copies = [];
	private static int? _parent;

	internal readonly record struct Scope(Random.State Live, int? Parent);

	internal static void EndLayer() => Copies.Clear();

	internal static void ItemCreated(Item item)
	{
		if (!WorldGenRandomIsolation.InStep && !_parent.HasValue)
		{
			return;
		}
		if (item.TryGetComponent<NonDescriptCan>(out var can))
		{
			Reserve(can, 11);
		}
		if (item.TryGetComponent<PlushScript>(out var plush))
		{
			Reserve(plush, 12);
		}
		if (item.TryGetComponent<SurvivorNote>(out var note))
		{
			Reserve(note, 13);
		}
	}

	internal static void Reserve(Component component, uint kind)
	{
		var stream = _parent.HasValue ? WorldSeed.PlacementStream(_parent.Value, 0, 0, kind)
			: WorldGenRandomIsolation.InStep ? WorldGenRandomIsolation.Stream(kind) : null;
		if (stream is not { } seed)
		{
			return;
		}
		var point = component.transform.position;
		var x = Mathf.RoundToInt(point.x * 256f);
		var y = Mathf.RoundToInt(point.y * 256f);
		var key = (seed, x, y);
		Copies.TryGetValue(key, out var copy);
		Copies[key] = copy + 1;
		Pending.Add(component, new Draw(WorldSeed.PlacementStream(seed, x, y, copy)));
	}

	internal static Scope? Begin(Component component)
	{
		if (!Pending.TryGetValue(component, out var draw))
		{
			return null;
		}
		Pending.Remove(component);
		var scope = new Scope(Random.state, _parent);
		_parent = draw.Seed;
		Random.InitState(draw.Seed);
		return scope;
	}

	internal static void Restore(Scope? scope)
	{
		if (scope is { } saved)
		{
			Random.state = saved.Live;
			_parent = saved.Parent;
		}
	}
}
