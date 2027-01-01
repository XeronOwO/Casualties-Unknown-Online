using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;

namespace CasualtiesCraft;

/// <summary>The host resolves the target once. Only that player's client changes their body and equipment.</summary>
internal sealed class CraftCommands
{
	private const string Apply = "command.apply";
	private const string Blood = "blueblood";
	private const string Locate = "locate_lime_lifepod";
	private const string Unlock = "unlock_brainsurgery";
	internal const string Prepare = "brainsurgery_prepared";
	internal const string Supplies = "oploots";
	private readonly CasualtiesCraftMod _mod;
	private readonly IModContext _context;
	private readonly CraftTableRequests _locations;
	private readonly HashSet<(ulong Run, ulong Serial)> _received = [];

	internal CraftCommands(CasualtiesCraftMod mod)
	{
		_mod = mod;
		_context = mod.Context;
		_locations = new CraftTableRequests(mod);
		if (!_context.Packets.Register(new ModPacket(Apply, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, Receive))))
		{
			throw new InvalidOperationException("Cannot register equipment commands.");
		}
		_context.SessionEnded += _received.Clear;
		var target = CommandArgument.Value("player", CommandArgumentKind.Selector).Optional();
		var amount = CommandArgument.Value("ml", CommandArgumentKind.Number);
		Register(Locate, [new()], "");
		Register(Blood,
			[new(CommandArgument.Choice("action", "setvolume", "addvolume"), amount, target),
				new(CommandArgument.Choice("action", "remove", "query"), target)],
			" <setvolume|addvolume> <ml> [player] | <remove|query> [player]");
		foreach (var action in new[] { Supplies, Prepare })
		{
			Register(action, [new(CommandArgument.Literal("at"), CommandArgument.Value("position", CommandArgumentKind.WorldPosition)),
				new(target)], " [player] | at <position>");
		}
		foreach (var action in new[] { Unlock, "level_18", "level_21", "level_25" })
		{
			Register(action, [new(target)], " [player]");
		}

		void Register(string name, CommandSyntax[] syntax, string suffix)
		{
			if (!_context.ConsoleCommands.Register(new ConsoleCommandDefinition(name, Text(name), Execute,
					CommandPermission.Cheat, CommandScope.HostRelayed, syntax, descriptionKey: Key(name), usage: "/" + name + suffix)))
			{
				throw new InvalidOperationException($"Cannot register /{name}.");
			}
		}
	}

	private static string Key(string id) => Catalog.Key("command", id);
	private string Text(string id, params string[] args) => _mod.Translate("command", id, args);
	private ConsoleAnswer Success(string id, params string[] args) => ConsoleAnswer.Ok(Text(id, args), Key(id), args);
	private ConsoleAnswer Refuse(string id, params string[] args) => ConsoleAnswer.Refused(Text(id, args), Key(id), args);
	private static string Number(float n) => n.ToString("0.###", CultureInfo.InvariantCulture);

	internal static bool TryNumber(string text, out float number) =>
		float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && float.IsFinite(number);

	internal static bool TryPoint(string token, out float x, out float y)
	{
		x = y = 0;
		var parts = token.Split(',');
		return parts.Length == 2 && TryNumber(parts[0], out x) && TryNumber(parts[1], out y);
	}

	private ConsoleAnswer Execute(ICommandInvocation call)
	{
		if (!call.Session.IsHost || !CraftScene.TryGet(_context, out var scene) || !_context.WorldState.CanWrite)
		{
			return Refuse("world");
		}
		var action = call.Name;
		if (action == Locate)
		{
			return _mod.Pod.Locate(out var a, out var b) ? Success("site", Number(a), Number(b)) : Refuse("no_pod");
		}
		var args = call.Arguments;
		if (action is Prepare or Supplies && args.Count == 2 && args[0].Equals("at", StringComparison.OrdinalIgnoreCase))
		{
			if (!TryPoint(args[1], out var x, out var y) || !Ready(x, y))
			{
				return Refuse("position");
			}
			if (action == Prepare && !_mod.Tables.Spawn(new(x, y), 1, true))
			{
				return Refuse("occupied");
			}
			CraftLoadout.Give(_mod, action, x, y, false);
			return Success("placed", Number(x), Number(y));
		}
		var amount = 0f;
		var slot = 0;
		if (action == Blood)
		{
			action = args[0].ToLowerInvariant();
			slot = 1;
			if (action is "setvolume" or "addvolume")
			{
				if (!TryNumber(args[1], out amount) || amount < 0)
				{
					return Refuse("amount");
				}
				slot = 2;
			}
		}
		var players = call.ResolvePlayers(args.Count > slot ? args[slot] : "@s");
		if (players.Count == 0)
		{
			return Refuse("missing");
		}
		var sites = new List<Vector2>();
		if (players.Count == 1)
		{
			return ApplyTo(players[0]);
		}

		var parts = new List<ConsoleAnswerPart>();
		var lines = new List<string>();
		var success = false;
		foreach (var player in players)
		{
			var result = ApplyTo(player);
			if (result.HasText && result.Key != null)
			{
				parts.Add(new ConsoleAnswerPart(result.Key, [.. result.Args ?? []]));
				lines.Add(result.Text!);
				success |= result.Kind == ConsoleAnswerKind.Success;
			}
		}
		if (parts.Count == 0)
		{
			return ConsoleAnswer.Silent;
		}
		var text = string.Join("\n", lines);
		return success ? ConsoleAnswer.Ok(text, parts) : ConsoleAnswer.Refused(text, parts);

		ConsoleAnswer ApplyTo(ulong target)
		{
			var name = call.PlayerName(target);
			if (name == null)
			{
				return Refuse("missing");
			}
			if (action == Unlock)
			{
				return _mod.Journal.Grant(target, false) ? Success("unlocked", name) : Refuse("unavailable", name);
			}
			if (action == "query")
			{
				var ml = target == call.LocalSteamId ? _mod.Blood.Volume : _mod.BloodSync.RemoteVolume(target);
				return Success("volume", name, Number(ml));
			}
			var result = action is "addvolume" or "setvolume" ? Success(action + "_ok", name, Number(amount)) : Success(action + "_ok", name);
			if (target == call.LocalSteamId)
			{
				if (action == Prepare && !CraftTableRequests.PlaceLocal(_mod, sites))
				{
					return Refuse("occupied_for", name);
				}
				return ApplyLocal(action, amount) ? result : Refuse("unavailable", name);
			}
			return call.AwaitPlayer(target, result, serial =>
			{
				bool Send(bool ready) => _context.Packets.SendToPeer(target, Apply,
					ModValue.Map(("scene", scene), ("serial", CraftScene.Id(serial)),
						("action", ModValue.Text(ready ? action : "refused")), ("amount", ModValue.Number(amount))));
				return action == Prepare ? _locations.Ask(target, scene, serial, sites, Send) : Send(true);
			});
		}
	}

	private bool Ready(float x, float y) => _mod.Game != null && GameBindings.Playing && CraftLoadout.InWorld(x, y);

	private bool ApplyLocal(string action, float amount)
	{
		if (action is "setvolume" or "addvolume" or "remove")
		{
			return _mod.BloodSync.SetVolume(amount, action == "addvolume");
		}
		if (_mod.Game == null || !GameBindings.Playing)
		{
			return false;
		}
		// Equipment must start within reach of the owner's current body, even just after a teleport.
		var here = PlayerCamera.main.body.transform.position;
		if (!CraftLoadout.InWorld(here.x, here.y))
		{
			return false;
		}
		CraftLoadout.Give(_mod, action, here.x, here.y, true);
		return true;
	}

	private void Receive(IModPacketContext packet)
	{
		var value = packet.Value;
		if (!CraftScene.ReadId(value, "serial", out var serial) || serial == 0)
		{
			return;
		}
		var applied = CraftScene.TryGet(_context, out var scene)
			&& value.TryGetField("scene", out var actual) && scene == actual && CraftScene.ReadId(scene, "run", out var run)
			&& value.TryGetField("action", out var word) && word.TryGetText(out var action)
			&& action is Prepare or Supplies or "level_18" or "level_21" or "level_25" or "setvolume" or "addvolume" or "remove"
			&& CraftScene.ReadNumber(value, "amount", out var amount) && amount >= 0
			&& _received.Add((run, serial)) && ApplyLocal(action, amount);
		_context.ConsoleCommands.ConfirmPlayerResult(serial, applied);
	}
}
