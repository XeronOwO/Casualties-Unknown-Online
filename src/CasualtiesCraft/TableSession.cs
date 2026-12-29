using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesCraft;

/// <summary>Buildings use the ordinary entity channel. Keep their sterility, facing and occupancy with the host.</summary>
internal sealed class TableSession
{
	private const string Request = "table.request";
	private const string Event = "table.state";
	private const string Receipt = "table.placed";
	private readonly CasualtiesCraftMod _mod;
	private readonly IModContext _context;
	private readonly HashSet<ulong> _used = [];
	private readonly Dictionary<ulong, Item> _pending = [];
	private ModValue? _scene;

	internal TableSession(CasualtiesCraftMod mod)
	{
		_mod = mod;
		_context = mod.Context;
		if (!_context.Packets.Register(new ModPacket(Request, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Apply, Receive)))
			|| !_context.Packets.Register(new ModPacket(Event, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, Project)))
			|| !_context.Packets.Register(new ModPacket(Receipt, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, Accept))))
		{
			throw new InvalidOperationException("Cannot register operating tables.");
		}
		_context.SessionEnded += Reset;
		_context.PlayerLeft += Depart;
	}

	private void Reset()
	{
		_scene = null;
		_pending.Clear();
		_used.Clear();
	}

	private void Depart(ulong member)
	{
		if (_context.Session.IsHost && _mod.Game is { } game)
		{
			foreach (var table in game.Tables)
			{
				if (table != null && table.State.Release(member))
				{
					Publish(table);
				}
			}
		}
	}

	private bool Ready()
	{
		if (!CraftScene.TryGet(_context, out var scene))
		{
			return false;
		}
		if (scene != _scene)
		{
			Reset();
			_scene = scene;
		}
		return true;
	}

	internal string? Key(Vector2 position)
	{
		if (!_context.GameState.TryGetRun(out var run))
		{
			return null;
		}
		return $"table.{run.LayerIndex}.{run.BiomeDepth}.{run.EndlessLoops}.{Mathf.RoundToInt(position.x * 100)}.{Mathf.RoundToInt(position.y * 100)}";
	}

	internal bool Spawn(Vector2 position, float condition, bool right)
	{
		var world = _context.WorldState;
		if (!world.CanWrite || !Ready() || _mod.Game == null || Key(position) is not { } key
			|| _mod.Game.NearestTable(position, 0.5f) != null || !world.TrySet(key, TableState.Encode(condition, right)))
		{
			return false;
		}
		if (_context.EntitySpawn.TrySpawn(OperatingTable.Building, position.x, position.y, 0))
		{
			return true;
		}
		world.TryRemove(key);
		return false;
	}

	internal void Place(Item pack, Vector2 position, bool right)
	{
		var id = pack.GetComponent<IModItemIdentity>()?.Id ?? 0;
		if (!Ready() || id == 0 || _used.Contains(id) || _pending.ContainsKey(id))
		{
			return;
		}
		if (_context.Session.IsHost)
		{
			if (Spawn(position, pack.condition, right))
			{
				_used.Add(id);
				Consume(pack, position);
			}
			return;
		}
		_pending[id] = pack;
		if (!_context.Packets.SendToHost(Request, Frame("place", position, id, right)))
		{
			_pending.Remove(id);
		}
	}

	private static void Consume(Item pack, Vector2 point)
	{
		var body = PlayerCamera.main.body;
		Object.Destroy(pack.gameObject);
		body.attackCooldown = 0.5f;
		body.armsAnimator.Play("ArmsSwing", -1, 0f);
		Sound.Play("steel", point);
	}

	private ModValue Frame(string action, Vector2 pos, ulong id, bool flag) => ModValue.Map(("scene", _scene!),
		("action", ModValue.Text(action)), ("x", ModValue.Number(pos.x)), ("y", ModValue.Number(pos.y)),
		("item", CraftScene.Id(id)), ("flag", ModValue.Boolean(flag)));

	private bool Read(ModValue frame, out Vector2 position)
	{
		position = default;
		if (!Ready() || !frame.TryGetField("scene", out var scene) || scene != _scene
			|| !CraftScene.ReadNumber(frame, "x", out var x) || !CraftScene.ReadNumber(frame, "y", out var y))
		{
			return false;
		}
		position = new Vector2(x, y);
		return true;
	}

	private void Accept(IModPacketContext message)
	{
		var frame = message.Value;
		if (Read(frame, out var position) && CraftScene.ReadId(frame, "item", out var id)
			&& frame.TryGetField("flag", out var flag) && flag.TryGetBoolean(out var accepted)
			&& _pending.Remove(id, out var pack) && accepted && pack != null && _used.Add(id))
		{
			Consume(pack, position);
		}
	}

	private void Receive(IModPacketContext packet)
	{
		var frame = packet.Value;
		if (!Read(frame, out var position) || !frame.TryGetField("action", out var verb) || !verb.TryGetText(out var action)
			|| !frame.TryGetField("flag", out var flag) || !flag.TryGetBoolean(out var right)
			|| !CraftScene.ReadId(frame, "item", out var id) || _mod.Game == null)
		{
			return;
		}
		var actor = packet.SenderSteamId;
		if (action == "place")
		{
			var placed = id != 0 && !_used.Contains(id) && CraftScene.Nearby(_context, actor, position.x, position.y, 7)
				&& _context.GameState.TryGetItem(id, out var item) && item.ItemId == SurgeryActions.Table
				&& item.Location == ModItemLocation.Carried && item.OwnerSteamId == actor
				&& WorldGeneration.world.GetBlock(WorldGeneration.world.WorldToBlockPos(position)) == 0
				&& Spawn(position, item.Condition, right);
			if (placed)
			{
				_used.Add(id);
			}
			_context.Packets.SendToPeer(actor, Receipt, Frame(action, position, id, placed));
			return;
		}
		var table = _mod.Game.NearestTable(position, 0.1f);
		if (table != null)
		{
			Act(table, actor, action);
		}
	}

	internal void RequestUse(OperatingTable table, string action)
	{
		if (!Ready())
		{
			return;
		}
		var session = _context.Session;
		if (session.IsHost)
		{
			Act(table, session.LocalSteamId, action);
		}
		else
		{
			_context.Packets.SendToHost(Request, Frame(action, table.transform.position, 0, false));
		}
	}

	private void Act(OperatingTable table, ulong actor, string action)
	{
		if (!table.Active)
		{
			return;
		}
		var pos = table.transform.position;
		var local = actor == _context.Session.LocalSteamId;
		if (action == "complete" && table.State.Patient == actor)
		{
			if (table.SecondsOccupied >= 57 && (local || CraftScene.Nearby(_context, actor, pos.x, pos.y, 6)))
			{
				_mod.Journal.Complete(actor);
			}
			table.State.Release(actor);
			Publish(table);
		}
		else if (action == "read" || action == "leave" && table.State.Release(actor))
		{
			Publish(table);
		}
		else if (local || CraftScene.Nearby(_context, actor, pos.x, pos.y, 6))
		{
			if (action == "remove" && (local || CraftScene.Holding(_context, actor, "wrench"))
				&& table.State.Dismantle(out var condition))
			{
				table.Dismantle(condition);
			}
			else if (action == "operate" && (local || CraftScene.Holding(_context, actor, SurgeryActions.Kit))
				&& table.State.Reserve(actor))
			{
				table.Reserved();
				Publish(table);
			}
		}
	}

	internal void Publish(OperatingTable table)
	{
		if (!Ready() || !_context.WorldState.CanWrite || table.Key == null)
		{
			return;
		}
		var pos = table.transform.position;
		var value = TableState.Encode(table.Condition, table.State.Right);
		_context.WorldState.TrySet(table.Key, value);
		if (_context.Session.MemberSteamIds.Count > 0)
		{
			_context.Packets.Broadcast(Event, ModValue.Map(("scene", _scene!), ("x", ModValue.Number(pos.x)),
				("y", ModValue.Number(pos.y)), ("state", value), ("patient", CraftScene.Id(table.State.Patient))));
		}
	}

	private void Project(IModPacketContext packet)
	{
		var frame = packet.Value;
		if (Read(frame, out var position) && frame.TryGetField("state", out var state)
			&& CraftScene.ReadId(frame, "patient", out var patient))
		{
			_mod.Game?.NearestTable(position, 0.1f)?.Project(state, patient);
		}
	}
}
