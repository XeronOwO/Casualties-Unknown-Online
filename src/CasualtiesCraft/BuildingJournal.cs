using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using HarmonyLib;

namespace CasualtiesCraft;

/// <summary>Recreate installed objects from the selected layer once the host has entered the world.</summary>
internal sealed class BuildingJournal
{
	private const string Removed = "building.removed";
	private readonly IModContext _context;
	private readonly List<BuildingEntity> _live = [];
	private (ulong Run, int Layer, int Depth, int Loop) _visit;
	private string? _prefix;

	internal BuildingJournal(IModContext context)
	{
		_context = context;
		if (!context.Packets.Register(new ModPacket(Removed, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, Remove))))
		{
			throw new InvalidOperationException("Cannot register building removals.");
		}
		context.SessionEnded += Clear;
	}

	internal void Clear()
	{
		_visit = default;
		_prefix = null;
		_live.Clear();
	}

	internal static string Prefix(int layer, int depth, int loop) =>
		FormattableString.Invariant($"installed.{layer}.{depth}.{loop}.");

	internal static string Key(string prefix, string id, float x, float y) =>
		FormattableString.Invariant($"{prefix}{id}.{(int)Math.Round(x * 100)}.{(int)Math.Round(y * 100)}");

	private static string Key(string prefix, BuildingEntity building)
	{
		var point = building.transform.position;
		return Key(prefix, building.id, point.x, point.y);
	}

	internal static bool Decode(string prefix, string key, out string id, out float x, out float y)
	{
		id = "";
		x = y = 0;
		if (!key.StartsWith(prefix, StringComparison.Ordinal))
		{
			return false;
		}
		var parts = key.Substring(prefix.Length).Split('.');
		if (parts.Length != 3 || parts[0] is not (OperatingTable.Building or "lime_note" or "plasticexplosive")
			|| !int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var left)
			|| !int.TryParse(parts[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var top))
		{
			return false;
		}
		id = parts[0];
		x = left / 100f;
		y = top / 100f;
		return key == Key(prefix, id, x, y);
	}

	internal void Track(BuildingEntity building)
	{
		_live.Add(building);
		if (_prefix != null && _context.WorldState.CanWrite)
		{
			Remember(building);
		}
	}

	internal void Forget(BuildingEntity building) => _live.Remove(building);

	private void Remember(BuildingEntity building)
	{
		var key = Key(_prefix!, building);
		var world = _context.WorldState;
		if (world.TryGet(key, out var saved) && saved != null && saved.TryGetNumber(out var health)
			&& health >= 0.5 && health < building.health)
		{
			building.health = (float)health;
		}
		else if (building.health >= 0.5f)
		{
			world.TrySet(key, ModValue.Number(building.health));
		}
	}

	internal void Update()
	{
		var session = _context.Session;
		var world = _context.WorldState;
		if (!GameBindings.Playing || !session.IsHost || !session.SessionActive || !world.CanWrite)
		{
			_prefix = null;
			return;
		}
		if (!_context.GameState.TryGetRun(out var run) || run.RunId == 0)
		{
			return;
		}
		var visit = (run.RunId, run.LayerIndex, run.BiomeDepth, run.EndlessLoops);
		if (_prefix != null && visit == _visit || !_context.GameState.TryGetPlayerPosition(session.LocalSteamId, out _, out _))
		{
			return;
		}
		_visit = visit;
		_prefix = Prefix(run.LayerIndex, run.BiomeDepth, run.EndlessLoops);
		var present = new HashSet<string>();
		foreach (var building in _live)
		{
			if (building != null && building.health >= 0.5f)
			{
				present.Add(Key(_prefix, building));
				Remember(building);
			}
		}
		var tables = "table." + _prefix.Substring("installed.".Length);
		foreach (var key in world.Keys)
		{
			if (key.StartsWith("installed.", StringComparison.Ordinal) && !key.StartsWith(_prefix, StringComparison.Ordinal)
				|| key.StartsWith("table.", StringComparison.Ordinal) && !key.StartsWith(tables, StringComparison.Ordinal))
			{
				world.TryRemove(key);
			}
			else if (!present.Contains(key) && Decode(_prefix, key, out var id, out var x, out var y)
				&& world.TryGet(key, out var value) && value != null && value.TryGetNumber(out var hp) && hp >= 0.5)
			{
				_context.EntitySpawn.TrySpawn(id, x, y, 0);
			}
		}
	}

	[HarmonyPatch(typeof(BuildingEntity), nameof(BuildingEntity.CheckDamage))]
	private static class Damage
	{
		private static void Prefix(BuildingEntity __instance)
		{
			if (__instance.id is OperatingTable.Building or "lime_note" or "plasticexplosive"
				&& GameBindings.Active is { } mod && mod.Buildings._live.Contains(__instance))
			{
				mod.Buildings.Changed(__instance);
			}
		}
	}

	private void Changed(BuildingEntity building)
	{
		var world = _context.WorldState;
		if (_prefix == null || !world.CanWrite || !GameBindings.Playing || building.indestructible)
		{
			return;
		}
		var key = Key(_prefix, building);
		if (building.health >= 0.5f)
		{
			world.TrySet(key, ModValue.Number(building.health));
			return;
		}
		if (!world.TryRemove(key))
		{
			return;
		}
		if (building.id == OperatingTable.Building && building.GetComponent<OperatingTable>().Key is { } state)
		{
			world.TryRemove(state);
		}
		// Charges already report their own disarm or blast with its sound and effect.
		if (building.id != "plasticexplosive" && _context.Session.MemberSteamIds.Count > 0
			&& CraftScene.TryGet(_context, out var scene))
		{
			_context.Packets.Broadcast(Removed, ModValue.Map(("scene", scene), ("key", ModValue.Text(key))));
		}
	}

	private void Remove(IModPacketContext message)
	{
		if (!CraftScene.TryGet(_context, out var scene) || !message.Value.TryGetField("scene", out var visit) || scene != visit
			|| !message.Value.TryGetField("key", out var field) || !field.TryGetText(out var key)
			|| !_context.GameState.TryGetRun(out var run))
		{
			return;
		}
		var prefix = Prefix(run.LayerIndex, run.BiomeDepth, run.EndlessLoops);
		foreach (var building in _live)
		{
			if (building != null && building.health >= 0.5f && Key(prefix, building) == key)
			{
				building.health = 0;
				return;
			}
		}
	}
}
