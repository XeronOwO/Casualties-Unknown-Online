using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;

namespace CasualtiesCraft;

/// <summary>The host places the table at the selected patient's position, even before a recent teleport is visible.</summary>
internal sealed class CraftTableRequests
{
	private const string AskPatient = "command.patient";
	private const string Reply = "command.location";
	private readonly CasualtiesCraftMod _mod;
	private readonly Dictionary<ulong, Pending> _pending = [];

	private sealed class Pending(ulong member, ModValue scene, int started, List<Vector2> sites, Func<bool, bool> send)
	{
		internal ulong Member { get; } = member;
		internal ModValue Scene { get; } = scene;
		internal int Started { get; } = started;
		internal List<Vector2> Sites { get; } = sites;
		internal Func<bool, bool> Send { get; } = send;
	}

	internal CraftTableRequests(CasualtiesCraftMod mod)
	{
		_mod = mod;
		var context = mod.Context;
		if (!context.Packets.Register(new ModPacket(AskPatient, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, Report)))
			|| !context.Packets.Register(new ModPacket(Reply, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Apply, Receive))))
		{
			throw new InvalidOperationException("Cannot register surgery placement.");
		}
		context.SessionEnded += _pending.Clear;
		context.PlayerLeft += member => Prune(member);
	}

	private void Prune(ulong member)
	{
		foreach (var entry in _pending.ToArray())
		{
			if (entry.Value.Member == member || Expired(entry.Value))
			{
				_pending.Remove(entry.Key);
			}
		}
	}

	private static bool Expired(Pending entry) => unchecked((uint)(Environment.TickCount - entry.Started)) >= 30_000;

	internal bool Ask(ulong member, ModValue scene, ulong serial, List<Vector2> sites, Func<bool, bool> send)
	{
		Prune(0);
		_pending.Add(serial, new(member, scene, Environment.TickCount, sites, send));
		if (_mod.Context.Packets.SendToPeer(member, AskPatient, ModValue.Map(("scene", scene), ("serial", CraftScene.Id(serial)))))
		{
			return true;
		}
		_pending.Remove(serial);
		return false;
	}

	private void Report(IModPacketContext request)
	{
		var frame = request.Value;
		if (!CraftScene.ReadId(frame, "serial", out var serial) || serial == 0)
		{
			return;
		}
		if (GameBindings.Playing && CraftScene.TryGet(_mod.Context, out var scene)
			&& frame.TryGetField("scene", out var expected) && expected == scene)
		{
			var here = PlayerCamera.main.body.transform.position;
			if (_mod.Context.Packets.SendToHost(Reply, ModValue.Map(("scene", scene), ("serial", CraftScene.Id(serial)),
				("x", ModValue.Number(here.x)), ("y", ModValue.Number(here.y)))))
			{
				return;
			}
		}
		_mod.Context.ConsoleCommands.ConfirmPlayerResult(serial, false);
	}

	private void Receive(IModPacketContext reply)
	{
		var frame = reply.Value;
		if (!CraftScene.ReadId(frame, "serial", out var serial) || !_pending.TryGetValue(serial, out var entry)
			|| entry.Member != reply.SenderSteamId || !frame.TryGetField("scene", out var scene) || scene != entry.Scene)
		{
			return;
		}
		_pending.Remove(serial);
		if (!Expired(entry) && CraftScene.TryGet(_mod.Context, out var current) && current == scene)
		{
			entry.Send(GameBindings.Playing && CraftScene.ReadNumber(frame, "x", out var x) && CraftScene.ReadNumber(frame, "y", out var y)
				&& Place(_mod, entry.Sites, new(x, y)));
		}
	}

	internal static bool PlaceLocal(CasualtiesCraftMod mod, List<Vector2> sites) =>
		GameBindings.Playing && Place(mod, sites, PlayerCamera.main.body.transform.position);

	private static bool Place(CasualtiesCraftMod mod, List<Vector2> sites, Vector2 position)
	{
		// Co-located patients in the same command share a site, but each receives their own kit.
		if (sites.Any(site => (site - position).sqrMagnitude <= 0.25f))
		{
			return true;
		}
		if (!CraftLoadout.InWorld(position.x, position.y) || !mod.Tables.Spawn(position, 1, true))
		{
			return false;
		}
		sites.Add(position);
		return true;
	}
}
