using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>The patient owns the simulation. The host keeps a separate save row for each patient.</summary>
internal sealed class BloodSession
{
	private const string Request = "blood.request";
	private const string Report = "blood.report";
	private const string Snapshot = "blood.snapshot";
	private readonly IModContext _context;
	private readonly BloodReserve _local;
	private readonly Dictionary<ulong, Sample> _members = [];
	private ulong _run;
	private ulong _localId;
	private bool _ready;
	private bool _volumeReplaced;
	private bool _oxygenCleared;
	private int? _lastTick;
	private Sample _sent;

	internal BloodSession(IModContext context, BloodReserve local)
	{
		_context = context;
		_local = local;
		if (!context.Packets.Register(new ModPacket(Request, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Apply, Reply)))
			|| !context.Packets.Register(new ModPacket(Report, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Validate, ValidateReport),
				new ModPacketHandler(ModPacketStage.Apply, ReceiveReport)))
			|| !context.Packets.Register(new ModPacket(Snapshot, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, ReceiveSnapshot))))
		{
			throw new InvalidOperationException("Cannot register the transfusion packets.");
		}
		context.SessionEnded += Reset;
		context.PlayerLeft += id => _members.Remove(id);
	}

	internal float RemoteVolume(ulong id) => _members.TryGetValue(id, out var sample) ? sample.Volume : 0f;

	internal bool HasBlueBlood()
	{
		if (_local.AppliesToLocalPlayer)
		{
			return true;
		}
		foreach (var member in _members)
		{
			if (member.Key != _localId && BloodReserve.IsBlue(member.Value.Volume))
			{
				return true;
			}
		}
		return false;
	}

	internal float DisplayVolume(int instanceId)
	{
		if (!_context.NativeApi.TryGetPlayerBodyOwner(instanceId, out var owner))
		{
			return 0f;
		}
		return owner == _localId ? _local.Volume : RemoteVolume(owner);
	}

	internal void Reset()
	{
		_run = 0;
		_localId = 0;
		_ready = false;
		_volumeReplaced = false;
		_oxygenCleared = false;
		_lastTick = null;
		_sent = default;
		_members.Clear();
		_local.Reset();
	}

	internal bool SetVolume(float amount, bool add = false)
	{
		if (!float.IsFinite(amount) || amount < 0)
		{
			return false;
		}
		Update(Environment.TickCount, true);
		var next = add ? _local.Volume + amount : amount;
		if (!float.IsFinite(next))
		{
			return false;
		}
		_local.Restore(next, next == 0 ? 0 : _local.StoredOxygen);
		if (_ready)
		{
			Publish(_context.Session);
		}
		else if (!add)
		{
			// A command can arrive before the first saved balance on a returning client.
			_volumeReplaced = true;
			_oxygenCleared |= amount == 0;
		}
		return true;
	}

	internal void Infuse(float ml)
	{
		// A dose given before the initial reply is added to the restored balance.
		Update(Environment.TickCount, true);
		_local.Infuse(ml);
		if (_ready)
		{
			Publish(_context.Session);
		}
	}

	internal void Update(int now, bool immediate = false)
	{
		if (!immediate && _lastTick.HasValue && unchecked((uint)(now - _lastTick.Value)) < 500)
		{
			return;
		}
		_lastTick = now;
		if (!_context.GameState.TryGetRun(out var run))
		{
			if (_run != 0)
			{
				Reset();
			}
			return;
		}
		var session = _context.Session;
		if (!session.SessionActive || session.LocalSteamId == 0 || run.RunId == 0)
		{
			return;
		}
		if (_run != run.RunId)
		{
			if (_run != 0)
			{
				Reset();
			}
			_run = run.RunId;
		}
		_localId = session.LocalSteamId;
		if (!_ready)
		{
			if (!session.IsHost)
			{
				_context.Packets.SendToHost(Request, RunValue);
				return;
			}
			if (!_context.WorldState.CanWrite)
			{
				return;
			}
			Restore(Read(session.LocalSteamId));
		}
		Publish(session);
	}

	private void Restore(Sample previous)
	{
		_sent = previous;
		_local.Restore((_volumeReplaced ? 0 : previous.Volume) + _local.Volume,
			(_oxygenCleared ? 0 : previous.Oxygen) + _local.StoredOxygen);
		_ready = true;
	}

	private void Publish(ISessionInfo session)
	{
		var current = new Sample(_local.Volume, _local.StoredOxygen);
		if (current.Volume == _sent.Volume && current.Oxygen == _sent.Oxygen)
		{
			return;
		}
		if (session.IsHost ? Commit(session.LocalSteamId, current)
			: _context.Packets.SendToHost(Report, ModValue.Map(("run", RunValue), ("blood", current.Encode()))))
		{
			_sent = current;
		}
	}

	private ModValue RunValue => ModValue.Integer(unchecked((long)_run));

	private static string Key(ulong member) => "blood." + member;

	private Sample Read(ulong member)
	{
		if (_members.TryGetValue(member, out var sample))
		{
			return sample;
		}
		if (_context.WorldState.TryGet(Key(member), out var saved) && Sample.TryRead(saved, out sample))
		{
			_members[member] = sample;
			return sample;
		}
		return default;
	}

	private bool Commit(ulong member, Sample sample)
	{
		var world = _context.WorldState;
		if (!world.CanWrite || !world.TrySet(Key(member), sample.Encode()))
		{
			return false;
		}
		var volumeChanged = RemoteVolume(member) != sample.Volume;
		_members[member] = sample;
		// Other bodies only draw the blood volume. Oxygen stays with the patient and host.
		if (volumeChanged && _context.Session.MemberSteamIds.Count > 0)
		{
			_context.Packets.Broadcast(Snapshot, Frame(member, new Sample(sample.Volume, 0f)));
		}
		return true;
	}

	private ModValue Frame(ulong member, Sample sample) => ModValue.Map(("run", RunValue),
		("member", ModValue.Integer(unchecked((long)member))), ("blood", sample.Encode()));

	private void Reply(IModPacketContext request)
	{
		if (!_ready || request.Value != RunValue || !_context.WorldState.CanWrite)
		{
			return;
		}
		var session = _context.Session;
		if (_local.Active)
		{
			_context.Packets.SendToPeer(request.SenderSteamId, Snapshot, Frame(session.LocalSteamId,
				new Sample(_local.Volume, 0f)));
		}
		foreach (var id in session.MemberSteamIds)
		{
			var sample = Read(id);
			if (id == request.SenderSteamId || sample.Volume > 0)
			{
				var visible = id == request.SenderSteamId ? sample : new Sample(sample.Volume, 0f);
				_context.Packets.SendToPeer(request.SenderSteamId, Snapshot, Frame(id, visible));
			}
		}
	}

	private bool ReadFrame(ModValue value, out Sample sample)
	{
		sample = default;
		return _run != 0 && value.TryGetField("run", out var run) && run == RunValue
			&& value.TryGetField("blood", out var blood) && Sample.TryRead(blood, out sample);
	}

	private void ValidateReport(IModPacketContext report)
	{
		if (!_ready || !ReadFrame(report.Value, out _) || report.Value.Fields?.Count != 2)
		{
			report.Refuse("Invalid transfusion report for the current run.");
		}
	}

	private void ReceiveReport(IModPacketContext report)
	{
		if (ReadFrame(report.Value, out var sample))
		{
			Commit(report.SenderSteamId, sample);
		}
	}

	private void ReceiveSnapshot(IModPacketContext update)
	{
		if (!ReadFrame(update.Value, out var sample) || !update.Value.TryGetField("member", out var field)
			|| !field.TryGetInteger(out var member) || member == 0)
		{
			return;
		}
		var id = unchecked((ulong)member);
		if (id != _context.Session.LocalSteamId)
		{
			_members[id] = sample;
		}
		else if (!_ready)
		{
			Restore(sample);
			Publish(_context.Session);
		}
	}

	private readonly struct Sample(float volume, float oxygen)
	{
		internal float Volume { get; } = volume;
		internal float Oxygen { get; } = oxygen;

		internal ModValue Encode() => ModValue.Map(("volume", ModValue.Number(Volume)), ("oxygen", ModValue.Number(Oxygen)));

		internal static bool TryRead(ModValue? value, out Sample sample)
		{
			sample = default;
			if (value == null || !Read(value, "volume", out var ml) || !Read(value, "oxygen", out var oxygen))
			{
				return false;
			}
			sample = new Sample(ml, oxygen);
			return true;
		}

		private static bool Read(ModValue value, string key, out float amount)
		{
			amount = 0;
			if (!value.TryGetField(key, out var field) || !field.TryGetNumber(out var number)
				|| !double.IsFinite(number) || number < 0 || number > float.MaxValue)
			{
				return false;
			}
			amount = (float)number;
			return true;
		}
	}
}
