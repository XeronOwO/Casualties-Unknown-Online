using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// A trader's authoritative state arrived (the host computed it — an
/// interaction, the world-entry snapshot, or the 5 s fallback) — the guest
/// applies the stock and trader fields. A private receipt completes the
/// identified action on its original character.
/// </summary>
[PacketHandler(NetMsg.TraderState, NetMessageDirection.HostToGuest)]
public sealed class TraderStateHandler(ILogger<TraderStateHandler> log)
	: PacketHandlerBase<TraderStateMsg, IWorldHandlerContext>
{
	private readonly ILogger<TraderStateHandler> _log = log;
	private readonly StreamLogWindow<ulong> _updates = new();
	private readonly Dictionary<(float X, float Y), (float Rep, int Items, int Value, int Total, byte Free, bool Moved)> _previous = [];
	private (ulong Sender, ulong Run, int Layer)? _world;

	protected override void Handle(ulong sender, TraderStateMsg msg, IWorldHandlerContext ctx)
	{
		ctx.World.FireTraderStateReceived(msg);
		if (msg.RequestId != Guid.Empty)
		{
			_log.LogInformation("[Trade] receipt {Request} accepted={Accepted} reaction={Reaction}.", msg.RequestId, msg.RejectedAction == 0, msg.Reaction);
			return;
		}
		if (ShouldLog(sender, ctx.World.CurrentGeneration, msg, Environment.TickCount, out var suppressed))
		{
			_log.LogInformation("[Trade] state received trader=({X:0.0},{Y:0.0}) rep={Rep} items={N} reject={Reject} ({Suppressed} updates since last sample).",
				msg.Position.X, msg.Position.Y, msg.Reputation, msg.Items.Length, msg.RejectedAction, suppressed);
			return;
		}

		_log.LogDebug("[Trade] state received trader=({X:0.0},{Y:0.0}) rep={Rep} items={N}.",
			msg.Position.X, msg.Position.Y, msg.Reputation, msg.Items.Length);
	}

	internal bool ShouldLog(ulong sender, WorldGenerationMsg? generation, TraderStateMsg msg, int now, out int suppressed)
	{
		var world = (sender, generation?.RunEpoch ?? 0, generation?.LayerIndex ?? 0);
		if (_world != world)
		{
			_previous.Clear();
			_updates.Reset();
			_world = world;
		}

		// A fallback visits every trader. Compare a trader with its own previous
		// state, not with whichever shop happened to precede it in the batch.
		var origin = msg.Origin ?? msg.Position;
		var key = (origin.X, origin.Y);
		var current = (msg.Reputation, msg.Items.Length, msg.ValueGiven, msg.TotalValueGiven, msg.FreeAmount, msg.DidMove);
		var changed = _previous.TryGetValue(key, out var last) && last != current;
		_previous[key] = current;
		return _updates.TryLog(sender, now, out suppressed, force: changed || msg.RejectedAction != 0);
	}
}
