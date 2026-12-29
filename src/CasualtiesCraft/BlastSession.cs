using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>Guests report contact or an exhausted bag. Only the host chooses a damage profile.</summary>
internal sealed class BlastSession
{
	private const string Request = "demolition.request";
	private const string Event = "demolition.event";
	internal const string Arm = "arm";
	internal const string Remove = "remove";
	internal const string Charge = "charge";
	internal const string Bag = "bag";
	private readonly CasualtiesCraftMod _mod;
	private readonly IModContext _context;
	private readonly HashSet<ulong> _spentBags = [];
	private readonly HashSet<ulong> _seen = [];
	private ModValue? _scene;
	private ulong _sequence;

	internal BlastSession(CasualtiesCraftMod mod)
	{
		_mod = mod;
		_context = mod.Context;
		if (!_context.Packets.Register(new ModPacket(Request, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Validate, ValidateRequest),
				new ModPacketHandler(ModPacketStage.Apply, HandleRequest)))
			|| !_context.Packets.Register(new ModPacket(Event, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, HandleEvent))))
		{
			throw new InvalidOperationException("Cannot register demolition events.");
		}
		_context.SessionEnded += Reset;
	}

	private void Reset()
	{
		_scene = null;
		_sequence = 0;
		_spentBags.Clear();
		_seen.Clear();
	}

	private bool InScene()
	{
		if (!CraftScene.TryGet(_context, out var scene))
		{
			return false;
		}
		if (_scene != scene)
		{
			Reset();
			_scene = scene;
		}
		return true;
	}

	internal static ModExplosion Profile(bool bag, float x, float y) => bag
		? new ModExplosion { X = x, Y = y, Radius = 20f, DisfigureChance = 0.15f }
		: new ModExplosion
		{
			X = x,
			Y = y,
			Radius = 6f,
			MaxMuscleDamage = 30f,
			MaxSkinDamage = 40f,
			BoneBreakChance = 0.04f,
			DislocationChance = 0f,
			DisfigureChance = 0f,
			MaxBleeding = 20f,
			ShrapnelChance = 0.2f,
			Velocity = 10f
		};

	private ModValue Frame(string action, float x, float y, ulong id, ulong sequence) =>
		ModValue.Map(("scene", _scene!), ("action", ModValue.Text(action)), ("x", ModValue.Number(x)),
			("y", ModValue.Number(y)), ("id", CraftScene.Id(id)), ("sequence", CraftScene.Id(sequence)));

	private bool Read(ModValue frame, out string action, out float x, out float y, out ulong id, out ulong sequence)
	{
		action = "";
		x = y = 0f;
		id = sequence = 0;
		return frame.Fields?.Count == 6 && InScene() && frame.TryGetField("scene", out var scene) && scene == _scene
			&& frame.TryGetField("action", out var name) && name.TryGetText(out action)
			&& CraftScene.ReadNumber(frame, "x", out x) && CraftScene.ReadNumber(frame, "y", out y)
			&& CraftScene.ReadId(frame, "id", out id) && CraftScene.ReadId(frame, "sequence", out sequence)
			&& (action == Bag ? id != 0 : id == 0 && action is Arm or Remove or Charge);
	}

	internal bool RequestHost(string action, float x, float y, ulong id = 0) =>
		!_context.Session.IsHost && InScene() && _context.Packets.SendToHost(Request, Frame(action, x, y, id, 0));

	internal bool Spent(ulong id) => _spentBags.Contains(id);

	internal bool Publish(string action, float x, float y, ulong id = 0)
	{
		if (!_context.Session.IsHost || !InScene() || action == Bag && (id == 0 || !_spentBags.Add(id)))
		{
			return false;
		}
		if (action is Charge or Bag && !_context.Explosions.TryDetonate(Profile(action == Bag, x, y)))
		{
			_spentBags.Remove(id);
			return false;
		}
		if (_context.Session.MemberSteamIds.Count > 0)
		{
			_context.Packets.Broadcast(Event, Frame(action, x, y, id, ++_sequence));
		}
		return true;
	}

	private void ValidateRequest(IModPacketContext packet)
	{
		var sender = packet.SenderSteamId;
		if (!Read(packet.Value, out var action, out var x, out var y, out _, out var sequence)
			|| sequence != 0 || action == Charge)
		{
			packet.Refuse("Invalid demolition request.");
			return;
		}
		if (action != Bag && (!CraftScene.Nearby(_context, sender, x, y, action == Arm ? 5f : 10f)
			|| action == Remove && !CraftScene.Holding(_context, sender, "wrench")))
		{
			packet.Refuse("Only a nearby player with the required tool can interact with a charge.");
		}
	}

	private void HandleRequest(IModPacketContext packet)
	{
		var sender = packet.SenderSteamId;
		if (!Read(packet.Value, out var action, out var x, out var y, out var id, out _))
		{
			return;
		}
		if (action == Bag)
		{
			// Derive the center from the carrier. A report never chooses a world target.
			if (!_spentBags.Contains(id) && _context.GameState.TryGetItem(id, out var item)
				&& item.ItemId == "largegravbag" && item.OwnerSteamId == sender
				&& item.Location is ModItemLocation.Carried or ModItemLocation.Contained or ModItemLocation.Applied
				&& item.Condition <= EquipmentRules.EmptyBag && _context.GameState.TryGetPlayerPosition(sender, out x, out y))
			{
				Publish(Bag, x, y, id);
			}
			return;
		}

		_mod.Game?.TouchCharge(action, x, y);
	}

	private void HandleEvent(IModPacketContext packet)
	{
		if (!Read(packet.Value, out var action, out var x, out var y, out var id, out var sequence)
			|| sequence == 0 || !_seen.Add(sequence))
		{
			return;
		}
		if (action == Bag)
		{
			if (!_spentBags.Add(id))
			{
				return;
			}
		}
		else
		{
			_mod.Game?.TouchCharge(action, x, y);
		}
		if (action is Charge or Bag)
		{
			_context.Explosions.TryReplay(Profile(action == Bag, x, y));
		}
	}
}
