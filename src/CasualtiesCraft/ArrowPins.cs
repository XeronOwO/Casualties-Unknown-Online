using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>Save the support cell with the arrow. Joiners can receive it before the native item exists.</summary>
internal sealed class ArrowPins
{
	private const string Request = "archery.supports";
	private const string Event = "archery.pin";
	private const string Key = "arrow.support";
	private readonly IModContext _context;
	private readonly ArcherySession _bows;
	private readonly Dictionary<ulong, Pin> _pins = [];
	private ModValue? _scene;
	private (ulong, int, int, int) _visit;
	private bool _requested;

	internal readonly struct Pin(float x, float y, float angle, float supportX, float supportY, float condition)
	{
		internal float X { get; } = x;
		internal float Y { get; } = y;
		internal float Angle { get; } = angle;
		internal float SupportX { get; } = supportX;
		internal float SupportY { get; } = supportY;
		internal float Condition { get; } = condition;

		internal ModValue Write() => ModValue.Map(("x", ModValue.Number(X)), ("y", ModValue.Number(Y)),
			("angle", ModValue.Number(Angle)), ("blockX", ModValue.Number(SupportX)),
			("blockY", ModValue.Number(SupportY)), ("condition", ModValue.Number(Condition)));

		internal static bool Read(ModValue? value, out Pin pin)
		{
			pin = default;
			if (value?.Fields?.Count != 6 || !CraftScene.ReadNumber(value, "x", out var x)
				|| !CraftScene.ReadNumber(value, "y", out var y) || !CraftScene.ReadNumber(value, "angle", out var angle)
				|| !CraftScene.ReadNumber(value, "blockX", out var bx) || !CraftScene.ReadNumber(value, "blockY", out var by)
				|| !CraftScene.ReadNumber(value, "condition", out var condition) || condition is <= 0f or > 1f
				|| Math.Abs(x - bx) > 1.1f || Math.Abs(y - by) > 1.1f)
			{
				return false;
			}
			pin = new Pin(x, y, angle, bx, by, condition);
			return true;
		}
	}

	internal ArrowPins(IModContext context, ArcherySession bows)
	{
		_context = context;
		_bows = bows;
		if (!context.Packets.Register(new ModPacket(Request, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Apply, SendSnapshot)))
			|| !context.Packets.Register(new ModPacket(Event, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, Receive))))
		{
			throw new InvalidOperationException("Cannot register arrow supports.");
		}
		context.SessionEnded += Reset;
	}

	private void Reset()
	{
		_pins.Clear();
		_visit = default;
		_scene = null;
		_requested = false;
	}

	internal void Update()
	{
		if (!_context.Session.SessionActive || !_context.GameState.TryGetRun(out var run) || run.RunId == 0)
		{
			return;
		}
		var visit = (run.RunId, run.LayerIndex, run.BiomeDepth, run.EndlessLoops);
		if (visit != _visit && CraftScene.TryGet(_context, out var scene))
		{
			Reset();
			_visit = visit;
			_scene = scene;
			_bows.ChangeScene(scene);
		}
		if (_pins.Count > 0 && _context.WorldState.CanWrite)
		{
			// A remote pickup may replace the world object without reparenting it locally.
			foreach (var id in _pins.Keys)
			{
				if (_context.GameState.TryGetItem(id, out var item) && item.Location != ModItemLocation.World)
				{
					Release(id);
					break;
				}
			}
		}
		if (!_requested && !_context.Session.IsHost && _scene != null)
		{
			_requested = _context.Packets.SendToHost(Request, _scene);
		}
	}

	internal bool TryGet(ulong id, out Pin pin) => _pins.TryGetValue(id, out pin);

	internal void Restore(ulong id)
	{
		if (_context.WorldState.CanWrite && _context.WorldState.Items.TryGet(id, Key, out var data) && Pin.Read(data, out var pin))
		{
			Publish(id, pin);
		}
	}

	internal void Set(ulong id, Pin pin)
	{
		if (id != 0 && _context.Session.IsHost)
		{
			_context.WorldState.Items.TrySet(id, Key, pin.Write());
			Publish(id, pin);
		}
	}

	internal void Release(ulong id)
	{
		if (id != 0 && _context.Session.IsHost && _pins.ContainsKey(id))
		{
			_context.WorldState.Items.TryRemove(id, Key);
			Publish(id, default);
		}
	}

	private ModValue Frame(ulong id, Pin pin) => ModValue.Map(("scene", _scene!), ("id", CraftScene.Id(id)),
		("pin", pin.Condition > 0 ? pin.Write() : ModValue.Boolean(false)));

	private void Publish(ulong id, Pin pin)
	{
		Apply(id, pin);
		if (_scene != null && _context.Session.MemberSteamIds.Count > 0)
		{
			_context.Packets.Broadcast(Event, Frame(id, pin));
		}
	}

	private void Apply(ulong id, Pin pin)
	{
		if (pin.Condition > 0f)
		{
			_pins[id] = pin;
		}
		else
		{
			_pins.Remove(id);
		}
	}

	private void SendSnapshot(IModPacketContext packet)
	{
		Update();
		if (_scene == packet.Value)
		{
			foreach (var entry in _pins)
			{
				_context.Packets.SendToPeer(packet.SenderSteamId, Event, Frame(entry.Key, entry.Value));
			}
		}
	}

	private void Receive(IModPacketContext packet)
	{
		Update();
		var value = packet.Value;
		if (value.Fields?.Count == 3 && value.TryGetField("scene", out var scene) && scene == _scene
			&& CraftScene.ReadId(value, "id", out var id) && id != 0 && value.TryGetField("pin", out var data)
			&& (Pin.Read(data, out var pin) || data == ModValue.Boolean(false)))
		{
			Apply(id, pin);
		}
	}
}
