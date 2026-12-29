using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>Bind the release to the existing arrow. Only the normal drop creates a moving world item.</summary>
internal sealed class ArcherySession
{
	private const string Intent = "archery.draw";
	private const string Pose = "archery.pose";
	private const string Hit = "archery.hit";
	private const string Contact = "archery.contact";
	private readonly IModContext _context;
	private readonly CasualtiesCraftMod _mod;
	private readonly Dictionary<ulong, Draw> _draws = [];
	private readonly Dictionary<ulong, Shot> _shots = [];
	private readonly Dictionary<ulong, (Shot Shot, ArrowPassage Path)> _paths = [];
	private readonly Dictionary<ulong, (Shot Shot, int Body, int Limb, int At)> _observed = [];
	private readonly Dictionary<ulong, ulong> _last = [];
	private ModValue? _scene;
	private ulong _next;
	private ulong _lastHit;
	private ulong _hit;

	internal readonly struct Draw(ulong shaft, int frame)
	{
		internal ulong Shaft { get; } = shaft;
		internal int Frame { get; } = frame;
	}

	internal readonly struct Shot(ulong owner, float power, int started, ulong serial, ulong activation)
	{
		internal ulong Owner { get; } = owner;
		internal float Power { get; } = power;
		internal int Started { get; } = started;
		internal ulong Serial { get; } = serial;
		internal ulong Activation { get; } = activation;
	}

	internal ArcherySession(CasualtiesCraftMod mod)
	{
		_mod = mod;
		_context = mod.Context;
		var packets = _context.Packets;
		if (!packets.Register(new ModPacket(Intent, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Validate, Validate),
				new ModPacketHandler(ModPacketStage.Apply, Receive)))
			|| !packets.Register(new ModPacket(Pose, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, ReceivePose)))
			|| !packets.Register(new ModPacket(Contact, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Apply, ReceiveContact)))
			|| !packets.Register(new ModPacket(Hit, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, ReceiveImpact))))
		{
			throw new InvalidOperationException("Cannot register archery events.");
		}
		_context.SessionEnded += Reset;
		_context.PlayerLeft += Remove;
	}

	private void Remove(ulong owner)
	{
		_last.Remove(owner);
		_draws.Remove(owner);
		foreach (var flight in _paths.Values)
		{
			flight.Path.Remove(owner);
		}
	}

	private void Reset()
	{
		_draws.Clear();
		_shots.Clear();
		_paths.Clear();
		_observed.Clear();
		_last.Clear();
		_scene = null;
		_next = _lastHit = _hit = 0;
	}

	private bool Current()
	{
		if (!CraftScene.TryGet(_context, out var scene))
		{
			return false;
		}
		ChangeScene(scene);
		return true;
	}

	internal Draw Seen(ulong owner) => _draws.TryGetValue(owner, out var draw) ? draw : default;

	internal void ChangeScene(ModValue scene)
	{
		if (_scene != scene)
		{
			Reset();
			_scene = scene;
		}
	}

	internal Shot Take(ulong shaft)
	{
		if (_shots.Count != 0 && Current() && _shots.Remove(shaft, out var shot)
			&& unchecked((uint)(Environment.TickCount - shot.Started)) <= 3000)
		{
			return shot;
		}
		return default;
	}

	// A loose throw has no bow. Its velocity still comes from the normal item stream.
	internal void Change(ulong shaft, int frame, float localPower)
	{
		if (shaft == 0 || !Current())
		{
			return;
		}
		var sender = _context.Session.LocalSteamId;
		var value = ModValue.Map(("scene", _scene!), ("shaft", CraftScene.Id(shaft)),
			("pvp", CraftScene.Id(_context.GameState.PvpActivationId)), ("frame", ModValue.Integer(frame)), ("serial", CraftScene.Id(++_next)));
		if (_context.Session.IsHost)
		{
			Apply(sender, shaft, frame, localPower, value);
		}
		else if (_context.Packets.SendToHost(Intent, value) && frame == Archery.Released)
		{
			Remember(sender, shaft, localPower, _next, value);
		}
	}

	private bool Read(ModValue value, out ulong shaft, out int frame, out ulong serial)
	{
		shaft = serial = 0;
		frame = 0;
		if (value.Fields?.Count != 5 || !CraftScene.ReadId(value, "pvp", out _) || !Current() || !value.TryGetField("scene", out var scene) || scene != _scene
			|| !CraftScene.ReadId(value, "shaft", out shaft) || shaft == 0
			|| !CraftScene.ReadId(value, "serial", out serial) || serial == 0
			|| !value.TryGetField("frame", out var part) || !part.TryGetInteger(out var raw) || raw is < 0 or > Archery.Released)
		{
			return false;
		}
		frame = (int)raw;
		return true;
	}

	private void Validate(IModPacketContext packet)
	{
		if (!Read(packet.Value, out _, out _, out var serial)
			|| _last.TryGetValue(packet.SenderSteamId, out var last) && serial <= last)
		{
			packet.Refuse("Invalid or stale archery action.");
		}
	}

	private void Receive(IModPacketContext packet)
	{
		var sender = packet.SenderSteamId;
		if (!Read(packet.Value, out var shaft, out var frame, out var serial))
		{
			return;
		}
		_last[sender] = serial;
		if (frame == 0)
		{
			Apply(sender, shaft, frame, 0f, packet.Value);
			return;
		}
		if (!_context.GameState.TryGetItem(shaft, out var item) || !Archery.Shaft(item.ItemId)
			|| item.OwnerSteamId != sender || item.Location is not (ModItemLocation.Carried or ModItemLocation.Contained)
			|| !_context.GameState.TryGetPlayer(sender, out var player) || player.Inventory?.HeldItem is not { } held)
		{
			return;
		}
		var bow = BowProfile.For(held.ItemId);
		if (bow.Force == 0f && (frame != Archery.Released || held.InstanceId != shaft))
		{
			return;
		}
		Apply(sender, shaft, frame, bow.Force > 0f ? bow.Power(held.SlotIndex) : 10f, packet.Value);
	}

	private void Apply(ulong owner, ulong shaft, int frame, float power, ModValue action)
	{
		if (frame == Archery.Released && CraftScene.ReadId(action, "serial", out var serial))
		{
			Remember(owner, shaft, power, serial, action);
		}
		Show(owner, shaft, frame);
		if (_context.Session.MemberSteamIds.Count > 0)
		{
			_context.Packets.Broadcast(Pose, ModValue.Map(("owner", CraftScene.Id(owner)), ("action", action)));
		}
	}

	private void Show(ulong owner, ulong shaft, int frame)
	{
		if (frame is 0 or Archery.Released)
		{
			_draws.Remove(owner);
		}
		else
		{
			_draws[owner] = new Draw(shaft, frame);
		}
	}

	private void ReceivePose(IModPacketContext packet)
	{
		if (CraftScene.ReadId(packet.Value, "owner", out var owner) && owner != _context.Session.LocalSteamId
			&& packet.Value.TryGetField("action", out var action) && Read(action, out var shaft, out var frame, out var serial))
		{
			if (frame == Archery.Released)
			{
				Remember(owner, shaft, 0f, serial, action);
			}
			Show(owner, shaft, frame);
		}
	}

	private void Remember(ulong owner, ulong shaft, float power, ulong serial, ModValue action)
	{
		// A distant shot can leave the viewer's loaded chunks before the item arrives.
		var now = Environment.TickCount;
		foreach (var entry in new List<KeyValuePair<ulong, Shot>>(_shots))
		{
			if (unchecked((uint)(now - entry.Value.Started)) > 3000)
			{
				_shots.Remove(entry.Key);
			}
		}
		foreach (var key in new List<ulong>(_observed.Keys))
		{
			if (unchecked((uint)(now - _observed[key].At)) > 1500)
			{
				_observed.Remove(key);
			}
		}
		_observed.Remove(shaft);
		CraftScene.ReadId(action, "pvp", out var activation);
		_shots[shaft] = new Shot(owner, power, now, serial,
			activation == _context.GameState.PvpActivationId ? activation : 0);
	}

	internal ArrowPassage Begin(ulong shaft, Shot shot)
	{
		var path = new ArrowPassage();
		_paths[shaft] = (shot, path);
		return path;
	}

	internal bool Active(ulong shaft, ArrowPassage path) =>
		_paths.TryGetValue(shaft, out var live) && live.Path == path;

	internal void End(ulong shaft, ArrowPassage? path)
	{
		if (path != null && Active(shaft, path))
		{
			_paths.Remove(shaft);
		}
	}

	internal bool Allowed(Shot shot, ulong player) =>
		Archery.CanHit(shot.Owner, player, _mod.ArrowSelfHarm.Value,
			shot.Activation != 0 && shot.Activation == _context.GameState.PvpActivationId);

	internal void Observe(ulong shaft, Shot shot, int body, int limb, float x, float y, float bodyVx, float bodyVy)
	{
		if (_context.Session.IsHost || !Allowed(shot, _context.Session.LocalSteamId) || !Current()
			|| _observed.ContainsKey(shaft))
		{
			return;
		}
		// Unity instance IDs stay local. An answer for an old body cannot injure its replacement.
		_observed[shaft] = (shot, body, limb, Environment.TickCount);
		_context.Packets.SendToHost(Contact, ModValue.Map(("scene", _scene!), ("shaft", CraftScene.Id(shaft)),
			("owner", CraftScene.Id(shot.Owner)), ("release", CraftScene.Id(shot.Serial)),
			("limb", ModValue.Integer(limb)), ("x", ModValue.Number(x)), ("y", ModValue.Number(y)),
			("vx", ModValue.Number(bodyVx)), ("vy", ModValue.Number(bodyVy))));
	}

	private void ReceiveContact(IModPacketContext packet)
	{
		var value = packet.Value;
		if (value.Fields?.Count == 9 && Current() && value.TryGetField("scene", out var scene) && scene == _scene
			&& CraftScene.ReadId(value, "shaft", out var shaft) && _paths.TryGetValue(shaft, out var live)
			&& CraftScene.ReadId(value, "owner", out var owner) && owner == live.Shot.Owner
			&& CraftScene.ReadId(value, "release", out var serial) && serial == live.Shot.Serial
			&& Allowed(live.Shot, packet.SenderSteamId)
			&& value.TryGetField("limb", out var part) && part.TryGetInteger(out var limb) && limb is >= 0 and < 64
			&& CraftScene.ReadNumber(value, "x", out var x) && CraftScene.ReadNumber(value, "y", out var y)
			&& CraftScene.ReadNumber(value, "vx", out var vx) && CraftScene.ReadNumber(value, "vy", out var vy))
		{
			live.Path.Report(packet.SenderSteamId, (int)limb, x, y, Environment.TickCount, vx, vy);
		}
	}

	internal bool Impact(ulong shaft, Shot shot, ulong victim, int body, int limb, float x, float y, float dx, float dy, float damage)
	{
		// Zero is a building or animal. It still needs its impact effect in co-op.
		if (!_context.Session.IsHost || !Current() || victim != 0 && !Allowed(shot, victim))
		{
			return false;
		}
		_mod.Game?.Impact(_mod, victim, body, limb, x, y, dx, dy, damage);
		if (_context.Session.MemberSteamIds.Count > 0)
		{
			_context.Packets.Broadcast(Hit, ModValue.Map(("scene", _scene!), ("serial", CraftScene.Id(++_hit)),
				("shaft", CraftScene.Id(shaft)), ("owner", CraftScene.Id(shot.Owner)), ("release", CraftScene.Id(shot.Serial)),
				("victim", CraftScene.Id(victim)), ("x", ModValue.Number(x)), ("y", ModValue.Number(y)),
				("dx", ModValue.Number(dx)), ("dy", ModValue.Number(dy)), ("damage", ModValue.Number(damage))));
		}
		return true;
	}

	private void ReceiveImpact(IModPacketContext packet)
	{
		var value = packet.Value;
		if (value.Fields?.Count == 11 && Current() && value.TryGetField("scene", out var scene) && scene == _scene
			&& CraftScene.ReadId(value, "shaft", out var shaft) && CraftScene.ReadId(value, "owner", out var owner)
			&& CraftScene.ReadId(value, "release", out var release)
			&& CraftScene.ReadId(value, "serial", out var serial) && serial > _lastHit
			&& CraftScene.ReadId(value, "victim", out var victim)
			&& CraftScene.ReadNumber(value, "x", out var x) && CraftScene.ReadNumber(value, "y", out var y)
			&& CraftScene.ReadNumber(value, "dx", out var dx) && CraftScene.ReadNumber(value, "dy", out var dy)
			&& CraftScene.ReadNumber(value, "damage", out var damage) && damage > 0f)
		{
			_lastHit = serial;
			var local = _observed.TryGetValue(shaft, out var seen) && seen.Shot.Owner == owner && seen.Shot.Serial == release;
			if (local)
			{
				_observed.Remove(shaft);
			}
			if (victim != _context.Session.LocalSteamId || local && Allowed(seen.Shot, victim)
				&& unchecked((uint)(Environment.TickCount - seen.At)) <= 1500)
			{
				_mod.Game?.Impact(_mod, victim, seen.Body, seen.Limb, x, y, dx, dy, damage);
			}
		}
	}
}
