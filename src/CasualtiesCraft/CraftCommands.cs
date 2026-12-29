using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>The host resolves the target once. Only that player's client changes their body and equipment.</summary>
internal sealed class CraftCommands
{
	private const string Apply = "command.apply";
	private const string Prefix = Catalog.ModId + "_";
	private const string Blood = "blueblood";
	private const string Locate = "locate_lime_lifepod";
	private const string Unlock = "unlock_brainsurgery";
	internal const string Prepare = "brainsurgery_prepared";
	internal const string Supplies = "oploots";
	private readonly CasualtiesCraftMod _mod;
	private readonly IModContext _context;
	private readonly HashSet<(ulong Run, ulong Serial)> _received = [];
	private ulong _serial;

	internal CraftCommands(CasualtiesCraftMod mod)
	{
		_mod = mod;
		_context = mod.Context;
		if (!_context.Packets.Register(new ModPacket(Apply, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, Receive))))
		{
			throw new InvalidOperationException("Cannot register equipment commands.");
		}
		_context.SessionEnded += _received.Clear;
		var target = CommandArgument.Value("position", CommandArgumentKind.WorldPosition).Optional();
		var amount = CommandArgument.Value("ml", CommandArgumentKind.Number);
		Register(Locate, [new()], "");
		Register(Blood,
			[new(CommandArgument.Choice("action", "setvolume", "addvolume"), amount, target),
				new(CommandArgument.Choice("action", "remove", "query"), target)],
			" <setvolume|addvolume> <ml> [position] | <remove|query> [position]");
		foreach (var action in new[] { Supplies, Prepare, Unlock, "level_18", "level_21", "level_25" })
		{
			Register(action, [new(target)], " [position]");
		}

		void Register(string action, CommandSyntax[] syntax, string suffix)
		{
			var name = Prefix + action;
			if (!_context.ConsoleCommands.Register(new ConsoleCommandDefinition(name, Text(action), Execute,
					CommandPermission.Cheat, CommandScope.HostRelayed, syntax, descriptionKey: Key(action), usage: "/" + name + suffix)))
			{
				throw new InvalidOperationException($"Cannot register /{name}.");
			}
		}
	}

	private static string Key(string id) => Catalog.Key("command", id);
	private string Text(string id, params string[] args) => _mod.Translate("command", id, args);
	private ConsoleAnswer Success(string id, params string[] args) => ConsoleAnswer.Ok(Text(id, args), Key(id), args);
	private ConsoleAnswer Refuse(string id) => ConsoleAnswer.Refused(Text(id), Key(id));
	private static string Number(float n) => n.ToString("0.###", CultureInfo.InvariantCulture);

	internal static bool TryNumber(string text, out float number) =>
		float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && float.IsFinite(number);

	internal static bool TryPoint(string token, out float x, out float y)
	{
		x = y = 0;
		var parts = token.Split(',');
		return parts.Length == 2 && TryNumber(parts[0], out x) && TryNumber(parts[1], out y);
	}

	private bool Target(ICommandInvocation call, string token, out ulong member, out float x, out float y)
	{
		member = 0;
		if (!TryPoint(token, out x, out y))
		{
			var ids = call.ResolvePlayers(token);
			if (ids.Count != 1 || !_context.GameState.TryGetPlayerPosition(ids[0], out x, out y))
			{
				return false;
			}
			member = ids[0];
			return true;
		}
		var best = 4f;
		var pointX = x;
		var pointY = y;
		var nearest = 0UL;
		Consider(call.RequesterSteamId);
		Consider(_context.Session.LocalSteamId);
		foreach (var id in _context.Session.MemberSteamIds)
		{
			Consider(id);
		}
		member = nearest;
		return true;

		void Consider(ulong id)
		{
			if (_context.GameState.TryGetPlayerPosition(id, out var a, out var b))
			{
				var distance = (a - pointX) * (a - pointX) + (b - pointY) * (b - pointY);
				if (distance < best)
				{
					best = distance;
					nearest = id;
				}
			}
		}
	}

	private ConsoleAnswer Execute(ICommandInvocation call)
	{
		if (!call.Session.IsHost || !CraftScene.TryGet(_context, out var scene) || !_context.WorldState.CanWrite)
		{
			return Refuse("world");
		}
		var action = call.Name.Substring(Prefix.Length);
		if (action == Locate)
		{
			return _mod.Pod.Locate(out var a, out var b) ? Success("site", Number(a), Number(b)) : Refuse("no_pod");
		}
		var args = call.Arguments;
		if (args.Count == 0 || !Target(call, args[^1], out var target, out var x, out var y))
		{
			return Refuse("position");
		}
		if (target == 0 && action is not (Prepare or Supplies))
		{
			return Refuse("missing");
		}
		if (action == Unlock)
		{
			return _mod.Journal.Grant(target, false) ? Success("unlocked") : Refuse("world");
		}
		var amount = 0f;
		if (action == Blood)
		{
			action = args[0].ToLowerInvariant();
			if (action == "query")
			{
				var ml = target == call.LocalSteamId ? _mod.Blood.Volume : _mod.BloodSync.RemoteVolume(target);
				return Success("volume", Number(ml));
			}
			if (action is "setvolume" or "addvolume" && (args.Count != 3 || !TryNumber(args[1], out amount) || amount < 0))
			{
				return Refuse("amount");
			}
		}
		if (_mod.Game == null || !GameBindings.Playing || !CraftLoadout.InWorld(x, y))
		{
			return Refuse("world");
		}
		if (action == Prepare && !_mod.Tables.Spawn(new(x, y), 1, true))
		{
			return Refuse("occupied");
		}
		if (target == 0 || target == call.LocalSteamId)
		{
			CraftLoadout.Give(_mod, action, amount, x, y, target != 0);
		}
		else if (!_context.Packets.SendToPeer(target, Apply, ModValue.Map(("scene", scene), ("serial", CraftScene.Id(++_serial)),
			("action", ModValue.Text(action)), ("amount", ModValue.Number(amount)), ("x", ModValue.Number(x)), ("y", ModValue.Number(y)))))
		{
			return Refuse("unavailable");
		}
		return Success(action + "_ok");
	}

	private void Receive(IModPacketContext packet)
	{
		var value = packet.Value;
		if (_mod.Game != null && GameBindings.Playing && CraftScene.TryGet(_context, out var scene)
			&& value.TryGetField("scene", out var actual) && scene == actual && CraftScene.ReadId(scene, "run", out var run)
			&& CraftScene.ReadId(value, "serial", out var serial) && serial != 0
			&& value.TryGetField("action", out var word) && word.TryGetText(out var action)
			&& action is Prepare or Supplies or "level_18" or "level_21" or "level_25" or "setvolume" or "addvolume" or "remove"
			&& CraftScene.ReadNumber(value, "x", out var x) && CraftScene.ReadNumber(value, "y", out var y)
			&& CraftLoadout.InWorld(x, y) && CraftScene.ReadNumber(value, "amount", out var amount) && amount >= 0
			&& _received.Add((run, serial)))
		{
			CraftLoadout.Give(_mod, action, amount, x, y, true);
		}
	}
}
