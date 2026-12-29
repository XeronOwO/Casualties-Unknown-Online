using System;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>Personal discoveries belong to the current expedition, independently of shared blueprints.</summary>
internal sealed class SurgeryJournal
{
	private const string Request = "surgery.read";
	private const string Result = "surgery.known";
	private readonly CasualtiesCraftMod _mod;
	private readonly IModContext _context;
	private ulong _run;
	internal bool ChipRemoved { get; private set; }
	private bool _ready;
	private int? _lastRequest;
	private ModValue? _pending;
	private int _attempts;

	internal SurgeryJournal(CasualtiesCraftMod mod)
	{
		_mod = mod;
		_context = mod.Context;
		if (!_context.Packets.Register(new ModPacket(Request, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Apply, ReceiveRequest)))
			|| !_context.Packets.Register(new ModPacket(Result, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, ReceiveResult))))
		{
			throw new InvalidOperationException("Cannot register surgical discoveries.");
		}
		_context.SessionEnded += Reset;
	}

	internal void Reset()
	{
		_run = 0;
		_ready = false;
		_mod.SurgeryUnlocked = false;
		ChipRemoved = false;
		_lastRequest = null;
		_pending = null;
		_attempts = 0;
	}

	private bool Active()
	{
		if (!_context.Session.SessionActive || !_context.GameState.TryGetRun(out var run) || run.RunId == 0)
		{
			if (_run != 0)
			{
				Reset();
			}
			return false;
		}
		if (_run != run.RunId)
		{
			Reset();
			_run = run.RunId;
		}
		return true;
	}

	internal void Update(int now)
	{
		if (_lastRequest.HasValue && unchecked((uint)(now - _lastRequest.Value)) < 500)
		{
			return;
		}
		_lastRequest = now;
		if (!Active() || _ready && _pending == null)
		{
			return;
		}
		if (_pending != null && ++_attempts > 8)
		{
			_pending = null;
		}
		Query(_pending);
	}

	internal void ReadChecklist(ulong instance, int intelligence)
	{
		if (intelligence >= 21 && instance != 0)
		{
			Read(ModValue.Map(("checklist", CraftScene.Id(instance))));
		}
	}

	internal void ReadNote(float x, float y) =>
		Read(ModValue.Map(("x", ModValue.Number(x)), ("y", ModValue.Number(y))));

	private void Read(ModValue evidence)
	{
		if (!Active() || _mod.SurgeryUnlocked || !CraftScene.TryGet(_context, out var scene))
		{
			return;
		}
		// A just-picked-up checklist can reach the kernel after the read action.
		_attempts = 0;
		_pending = ModValue.Map(("scene", scene), ("source", evidence));
		Query(_pending);
	}

	private void Query(ModValue? evidence)
	{
		if (_context.Session.IsHost)
		{
			Respond(_context.Session.LocalSteamId, evidence);
		}
		else
		{
			_context.Packets.SendToHost(Request, evidence ?? CraftScene.Id(_run));
		}
	}

	private void ReceiveRequest(IModPacketContext packet)
	{
		if (Active())
		{
			Respond(packet.SenderSteamId, packet.Value == CraftScene.Id(_run) ? null : packet.Value);
		}
	}

	private void Respond(ulong reader, ModValue? request)
	{
		if (!_context.WorldState.CanWrite || reader == 0)
		{
			return;
		}
		if (request == null)
		{
			Reply(reader, Known(reader), false, false);
			return;
		}
		if (!request.TryGetField("scene", out var scene) || !CraftScene.TryGet(_context, out var current) || scene != current
			|| !request.TryGetField("source", out var source))
		{
			return;
		}
		if (CraftScene.ReadId(source, "checklist", out var id))
		{
			if (_context.GameState.TryGetItem(id, out var item) && item.OwnerSteamId == reader
				&& item.ItemId == "brainsurgerychecklist" && item.Location is ModItemLocation.Carried or ModItemLocation.Contained)
			{
				Grant(reader, false);
			}
		}
		else if (CraftScene.ReadNumber(source, "x", out var x) && CraftScene.ReadNumber(source, "y", out var y)
			&& _mod.Game?.HasNote(x, y) == true && CraftScene.Nearby(_context, reader, x, y, 6f))
		{
			Grant(reader, true);
		}
	}

	private static string Key(ulong reader) => "surgery.known." + reader;

	private bool Known(ulong reader) => _context.WorldState.TryGet(Key(reader), out var value)
		&& value != null && value.TryGetBoolean(out var known) && known;

	internal bool Grant(ulong reader, bool note)
	{
		if (!Active() || !_context.Session.IsHost || reader == 0 || !_context.WorldState.CanWrite)
		{
			return false;
		}
		var learned = !Known(reader);
		if (learned && !_context.WorldState.TrySet(Key(reader), ModValue.Boolean(true)))
		{
			return false;
		}
		Reply(reader, true, learned, learned && note);
		return true;
	}

	internal bool Complete(ulong reader)
	{
		if (!Active() || !_context.Session.IsHost || !_context.WorldState.CanWrite || reader == 0
			|| _context.WorldState.TryGet("surgery.chip." + reader, out _)
			|| !_context.WorldState.TrySet("surgery.chip." + reader, ModValue.Boolean(true)))
		{
			return false;
		}
		Reply(reader, Known(reader), false, false, true);
		return true;
	}

	private void Reply(ulong reader, bool known, bool learned, bool award, bool reward = false)
	{
		var removed = _context.WorldState.TryGet("surgery.chip." + reader, out var flag)
			&& flag != null && flag.TryGetBoolean(out var chip) && chip;
		if (reader == _context.Session.LocalSteamId)
		{
			Apply(known, learned, award, removed, reward);
			return;
		}
		_context.Packets.SendToPeer(reader, Result, ModValue.Map(("run", CraftScene.Id(_run)), ("known", ModValue.Boolean(known)),
			("learned", ModValue.Boolean(learned)), ("award", ModValue.Boolean(award)),
			("removed", ModValue.Boolean(removed)), ("reward", ModValue.Boolean(reward))));
	}

	private void ReceiveResult(IModPacketContext packet)
	{
		var value = packet.Value;
		if (Active() && CraftScene.ReadId(value, "run", out var run) && run == _run
			&& value.TryGetField("known", out var state) && state.TryGetBoolean(out var known)
			&& value.TryGetField("learned", out var change) && change.TryGetBoolean(out var learned)
			&& value.TryGetField("award", out var bonus) && bonus.TryGetBoolean(out var award)
			&& value.TryGetField("removed", out var chip) && chip.TryGetBoolean(out var removed)
			&& value.TryGetField("reward", out var drop) && drop.TryGetBoolean(out var reward))
		{
			Apply(known, learned, award, removed, reward);
		}
	}

	private void Apply(bool known, bool learned, bool award, bool removed, bool reward)
	{
		_ready = true;
		if (removed && !ChipRemoved)
		{
			ChipRemoved = true;
			if (reward)
			{
				_mod.Game?.RecoverChip(_mod);
			}
		}
		if (!known || _mod.SurgeryUnlocked)
		{
			return;
		}
		_pending = null;
		_mod.SurgeryUnlocked = true;
		if (learned)
		{
			_mod.Game?.LearnSurgery(_mod, award);
		}
	}
}
