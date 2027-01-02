using CasualtiesUnknownOnline.GameState.Domains.World;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Permissions;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Native verbs that must go through the same authority as slash, binds and repeats.</summary>
internal sealed class NativeGameplayCommands(
	ISessionControl session,
	IEntitySyncControl entities,
	IWorldControl world,
	PacketSender sender,
	CommandReceipts receipts,
	IHostRules rules,
	CheatPermissions grants,
	IWorldSummonControl summon,
	IPlayerInteractionControl interaction,
	IWorldTimeControl clock,
	ModContentResourceLocationSource items,
	IWorldCommandView? view = null,
	INativeGameplay? game = null) : IHostConsoleGroup
{
	[ConsoleCommand("coagulate", "Stop bleeding.", CommandPermission.Cheat,
		"/coagulate [target]", CommandArgumentKind.Selector)]
	private ConsoleAnswer Coagulate(IReadOnlyList<string> args) => AnswerOnHost("coagulate", session.LocalSteamId, args);

	[ConsoleCommand("resetskills", "Reset all skills and XP.", CommandPermission.Cheat,
		"/resetskills [target]", CommandArgumentKind.Selector)]
	private ConsoleAnswer ResetSkills(IReadOnlyList<string> args) => AnswerOnHost("resetskills", session.LocalSteamId, args);

	[ConsoleCommand("addxp", "Grant skill experience.", CommandPermission.Cheat,
		"/addxp [target] <str|res|int> <amount>", CommandArgumentKind.Selector, Aliases = new[] { "experience", "xp" })]
	private ConsoleAnswer AddXp(IReadOnlyList<string> args) => AnswerOnHost("addxp", session.LocalSteamId, args);

	[ConsoleCommand("amputate", "Remove a limb.", CommandPermission.Cheat,
		"/amputate [target] <limb>", CommandArgumentKind.Selector)]
	private ConsoleAnswer Amputate(IReadOnlyList<string> args) => AnswerOnHost("amputate", session.LocalSteamId, args);

	[ConsoleCommand("reattach", "Reattach a limb.", CommandPermission.Cheat,
		"/reattach [target] <limb>", CommandArgumentKind.Selector)]
	private ConsoleAnswer Reattach(IReadOnlyList<string> args) => AnswerOnHost("reattach", session.LocalSteamId, args);

	[ConsoleCommand("setbodyfield", "Set a body value.", CommandPermission.Cheat,
		"/setbodyfield [target] <field> <value>", CommandArgumentKind.Selector)]
	private ConsoleAnswer SetBodyField(IReadOnlyList<string> args) => AnswerOnHost("setbodyfield", session.LocalSteamId, args);

	[ConsoleCommand("setlimbfield", "Set a limb value.", CommandPermission.Cheat,
		"/setlimbfield [target] <limb> <field> <value>", CommandArgumentKind.Selector)]
	private ConsoleAnswer SetLimbField(IReadOnlyList<string> args) => AnswerOnHost("setlimbfield", session.LocalSteamId, args);

	[ConsoleCommand("addliquid", "Fill the main-hand container.", CommandPermission.Cheat,
		"/addliquid [target] <liquid> <ml>", CommandArgumentKind.Selector)]
	private ConsoleAnswer AddLiquid(IReadOnlyList<string> args) => AnswerOnHost("addliquid", session.LocalSteamId, args);

	[ConsoleCommand("starterkit", "Grant the native starter kit.", CommandPermission.Cheat,
		"/starterkit [target]", CommandArgumentKind.Selector)]
	private ConsoleAnswer StarterKit(IReadOnlyList<string> args) => AnswerOnHost("starterkit", session.LocalSteamId, args);

	[ConsoleCommand("talk", "Make your character speak.", CommandPermission.Anyone,
		"/talk [target] <message>", CommandArgumentKind.Selector)]
	private ConsoleAnswer Talk(IReadOnlyList<string> args) => AnswerOnHost("talk", session.LocalSteamId, args);

	[ConsoleCommand("locate", "Find an object and teleport to it.", CommandPermission.Cheat,
		"/locate [target] <object> [index]", CommandArgumentKind.Selector)]
	private ConsoleAnswer Locate(IReadOnlyList<string> args) => AnswerOnHost("locate", session.LocalSteamId, args);

	[ConsoleCommand("fullbright", "Toggle full lighting.", CommandPermission.Cheat,
		"/fullbright [target]", CommandArgumentKind.Selector)]
	private ConsoleAnswer FullBright(IReadOnlyList<string> args) => AnswerOnHost("fullbright", session.LocalSteamId, args);

	[ConsoleCommand("saveandquit", "Save the shared run and return to the menu.", CommandPermission.HostOnly,
		"/saveandquit")]
	private ConsoleAnswer SaveAndQuit(IReadOnlyList<string> args) => AnswerOnHost("saveandquit", session.LocalSteamId, args);

	[ConsoleCommand("timescale", "Request a shared world speed.", CommandPermission.Cheat,
		"/timescale <1|5|20>")]
	private ConsoleAnswer TimeScale(IReadOnlyList<string> args) => AnswerOnHost("timescale", session.LocalSteamId, args);

	[ConsoleCommand("applylayermodifier", "Turn a layer modifier on or off. Omit the switch to enable it.", CommandPermission.Cheat,
		"/applylayermodifier <index> [true|false]")]
	private ConsoleAnswer ApplyLayerModifier(IReadOnlyList<string> args) => AnswerOnHost("applylayermodifier", session.LocalSteamId, args);

	[ConsoleCommand("spawn", "Spawn an item or entity.", CommandPermission.Cheat,
		"/spawn <id> [position] [condition] [count]", CommandArgumentKind.ResourceLocation)]
	private ConsoleAnswer Spawn(IReadOnlyList<string> args) => AnswerOnHost("spawn", session.LocalSteamId, args);

	[ConsoleCommand("spawncategory", "Spawn items from a loot category.", CommandPermission.Cheat,
		"/spawncategory <category> [position]")]
	private ConsoleAnswer SpawnCategory(IReadOnlyList<string> args) => AnswerOnHost("spawncategory", session.LocalSteamId, args);

	[ConsoleCommand("plushies", "Spawn the plushie collection.", CommandPermission.Cheat,
		"/plushies")]
	private ConsoleAnswer Plushies(IReadOnlyList<string> args) => AnswerOnHost("plushies", session.LocalSteamId, args);

	[ConsoleCommand("explode", "Trigger an explosion.", CommandPermission.Cheat,
		"/explode <position> [parameters...]")]
	private ConsoleAnswer Explode(IReadOnlyList<string> args) => AnswerOnHost("explode", session.LocalSteamId, args);

	[ConsoleCommand("floodfill", "Fill connected space with liquid.", CommandPermission.Cheat,
		"/floodfill <position> <liquid>")]
	private ConsoleAnswer FloodFill(IReadOnlyList<string> args) => AnswerOnHost("floodfill", session.LocalSteamId, args);

	public ConsoleAnswer AnswerOnHost(string command, ulong requester, IReadOnlyList<string> args)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive || !session.LocalInWorld
			|| world.CurrentGeneration is not { } generation || game is null || args.Count == 0
			|| (requester != session.LocalSteamId && (!session.TryGetMember(requester, out var member)
				|| !member.Handshaken || !member.InWorld)))
		{
			return Unavailable();
		}

		var players = CommandPlayerTargets.Read(session, entities, requester);
		if (players.Count == 0)
		{
			return Unavailable();
		}

		if (command == "saveandquit")
		{
			return requester == session.LocalSteamId && args.Count == 1 ? Apply(command, []) : Invalid(command);
		}

		if (command == "timescale")
		{
			if (!WorldTimePolicy.AllowsManualChange(rules.ManualWorldSpeedPermission, requester == session.LocalSteamId))
			{
				return ConsoleAnswer.Refused("Manual speed changes are disabled for you.", "native.speed");
			}

			if (args.Count != 2 || args[1] is not ("1" or "5" or "20"))
			{
				return Invalid(command);
			}

			if (requester == session.LocalSteamId)
			{
				return Apply(command, [args[1]]);
			}

			// Keep the real initiator so a later HostOnly rule can retire a member's request.
			var speed = args[1] switch { "5" => WorldTimeSpeed.Fast, "20" => WorldTimeSpeed.SuperFast, _ => WorldTimeSpeed.Normal };
			clock.FireRequestReceived(requester, speed, WorldTimeRequestKind.Manual);
			return ConsoleAnswer.Ok("Requested a speed change.", "native.speed_requested", args[1]);
		}

		if (NativeGameplayPolicy.PositionIndex(command) > 0 || command == "plushies")
		{
			return WorldAction(command, requester, players, generation, args);
		}

		if (command == "applylayermodifier")
		{
			return Layer(command, args);
		}

		return PlayerAction(command, requester, players, generation, args);
	}

	private ConsoleAnswer PlayerAction(string command, ulong requester, IReadOnlyList<CommandSelectorResolver.Target> players,
		WorldGenerationMsg generation, IReadOnlyList<string> args)
	{
		var explicitTarget = args.Count > 1 && NativeGameplayPolicy.HasTarget(command, args, players);
		var target = explicitTarget ? args[1] : "@s";
		string[] values = [.. args.Skip(explicitTarget ? 2 : 1)];
		if (!explicitTarget && values.Length > 0)
		{
			values[0] = CommandLineTokenizer.Unquote(values[0]);
		}

		if (command == "talk")
		{
			values = [string.Join(" ", values)];
		}

		if (!NativeGameplayPolicy.ValidOwnerAction(command, values))
		{
			return Invalid(command);
		}

		var selected = CommandSelectorResolver.Resolve(target, players, out var ambiguous);
		if (ambiguous)
		{
			return CommandMemberTargets.Ambiguous();
		}

		if (selected.Count == 0)
		{
			return ConsoleAnswer.Refused($"No player matches {target}.", "selector.answer.no_match", target);
		}

		if (command == "talk" && requester != session.LocalSteamId && selected.Any(id => id != requester)
			&& (!rules.AllowMemberCheatVerbs || !grants.IsGranted(requester)))
		{
			return ConsoleAnswer.Refused("Only the speaker can use /talk without a cheat grant.", "native.owner");
		}

		var result = selected.Count == 1
			? ConsoleAnswer.Ok($"Applied /{command}.", "native.applied", command, selected.First().ToString(CultureInfo.InvariantCulture))
			: Count(command, selected.Count, selected.Count);
		return receipts.Run(requester, command, generation, selected, result,
			(targetId, id) => targetId == session.LocalSteamId
				? game!.TryApply(command, values)
				: Send(targetId, requester, generation, command, values, id));
	}

	private ConsoleAnswer WorldAction(string command, ulong requester, IReadOnlyList<CommandSelectorResolver.Target> players,
		WorldGenerationMsg generation, IReadOnlyList<string> args)
	{
		if (view is null || !view.TryRead(out var grid, out var local, out _) || world.Decisions.Run?.BiomeDepth != view.BiomeDepth)
		{
			return Unavailable();
		}

		var origin = requester == session.LocalSteamId ? local : players.First(p => p.IsExecutor).Position;
		if (command == "plushies")
		{
			return args.Count == 1 ? Create(command, origin, "plushie", game!.PlushieCount, 1f, WorldSummonKind.Item) : Invalid(command);
		}

		var index = NativeGameplayPolicy.PositionIndex(command);
		if (args.Count <= index || !NativeGameplayPolicy.Position(args[index], origin, grid, out var position))
		{
			return Invalid(command);
		}

		var point = NativeGameplayPolicy.Coordinates(position);
		switch (command)
		{
			case "spawn":
				var condition = 1f;
				var amount = 1;
				if (args.Count > 5 || (args.Count >= 4 && !NativeGameplayPolicy.Condition(args[3], out condition))
					|| (args.Count == 5 && (!int.TryParse(args[4], out amount) || amount is < 1 or > 128)))
				{
					return Invalid(command);
				}

				// Check both kinds before the first creation or automatic pickup.
				var token = args[1];
				var prefab = ContentId.TryParse(token, out var address) ? address.Path : token;
				var item = game!.IsItem(prefab) && ItemDefinitionId.TryResolve(token, items, out _);
				var entity = items.TryResolveEntity(token, out _) && game.IsEntity(prefab);
				if (item && entity)
				{
					return ConsoleAnswer.Refused($"'{token}' matches both an item and an entity. Use /summon item {token} or /summon entity {token}.",
						"native.spawn_ambiguous", token);
				}

				if (!item && !entity)
				{
					return ConsoleAnswer.Refused($"No item or world entity matches '{token}'.", "native.spawn_unknown", token);
				}

				var dx = position.X - origin.X;
				var dy = position.Y - origin.Y;
				var pickup = item && dx * dx + dy * dy < 4f ? requester : 0;
				return Create(command, position, prefab, amount, condition, item ? WorldSummonKind.Item : WorldSummonKind.Entity, pickup);
			case "spawncategory" when args.Count == 3:
				var category = game!.Category(args[1]);
				if (category.Count == 0)
				{
					return Invalid(command);
				}

				var placed = category.Count(id =>
				{
					var drop = game.CategoryDropPoint(position);
					var destination = new WorldSummonPosition(null, drop.X, drop.Y);
					return summon.Summon(id, WorldSummonKind.Item, destination, "").Kind != ConsoleAnswerKind.Refusal;
				});
				return placed == category.Count ? Created(command, placed) : Count(command, placed, category.Count);
			case "floodfill" when args.Count == 3 && byte.TryParse(args[2], out _):
				return Apply(command, [point, args[2]]);
			case "explode":
				string[] blast = [point, .. args.Skip(2)];
				if (!NativeGameplayPolicy.ExplosionArguments(blast))
				{
					return Invalid(command);
				}

				var result = Apply(command, blast);
				if (result.Kind != ConsoleAnswerKind.Refusal)
				{
					// The world has already changed. The host owns this effect
					// even when a member requested it or has since disconnected.
					foreach (var observer in session.InWorldRemoteSteamIds())
					{
						Send(observer, session.LocalSteamId, generation, command, blast, 0);
					}
				}

				return result;
			default:
				return Invalid(command);
		}
	}

	private ConsoleAnswer Create(string command, NetVector2 origin, string id, int count, float condition, WorldSummonKind kind, ulong pickup = 0)
	{
		if (count < 1 || string.IsNullOrWhiteSpace(id))
		{
			return Invalid(command);
		}

		var item = kind == WorldSummonKind.Item;
		for (var i = 0; i < count; i++)
		{
			var x = command == "plushies" ? origin.X + (i - count * 0.5f) * 3.5f : origin.X;
			var state = item ? SpawnState(command, id, i, condition) : "";
			var answer = pickup != 0 && item
				? interaction.GiveItem(pickup, id, 1, state)
				: summon.Summon(id, kind, new WorldSummonPosition(null, x, origin.Y), state);
			if (answer.Kind == ConsoleAnswerKind.Refusal)
			{
				return i == 0 ? answer : Count(command, i, count);
			}
		}

		return Created(command, count);
	}

	private static ConsoleAnswer Created(string command, int count) =>
		ConsoleAnswer.Ok($"Created {count} objects.", "native.created", count.ToString(CultureInfo.InvariantCulture), command);

	private string SpawnState(string command, string id, int index, float condition)
	{
		if (command == "plushies")
		{
			return "{Components:{PlushScript:{index:" + index.ToString(CultureInfo.InvariantCulture) + "}}}";
		}

		if (command == "spawn" && game!.MagazineCapacity(id) is { } capacity)
		{
			var rounds = ((int)Math.Round(capacity * condition)).ToString(CultureInfo.InvariantCulture);
			return "{Condition:" + WorldCoordinates.Exact(condition) + ",Components:{AmmoScript:{rounds:" + rounds + "}}}";
		}

		return condition == 1f ? "" : "{Condition:" + WorldCoordinates.Exact(condition) + "}";
	}

	private ConsoleAnswer Layer(string command, IReadOnlyList<string> args)
	{
		var enabled = true;
		if (args.Count is < 2 or > 3 || !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var index)
			|| (uint)index >= LayerModifierChange.Count || (args.Count == 3 && !bool.TryParse(args[2], out enabled)))
		{
			return Invalid(command);
		}
		var decisions = world.Decisions;
		if (decisions.Generation is not { } generation || decisions.Run is not { } run)
		{
			return Unavailable();
		}
		if (LayerModifierChange.Active(run, index) != enabled
			&& (game!.PlanModifier(index, enabled, run.ModifierRevision + 1) is not { } change
				|| !decisions.ChangeModifier(generation, change)))
		{
			return Failed(command);
		}
		var id = index.ToString(CultureInfo.InvariantCulture);
		return enabled ? ConsoleAnswer.Ok($"Layer modifier {id} is on.", "native.modifier_on", id)
			: ConsoleAnswer.Ok($"Layer modifier {id} is off.", "native.modifier_off", id);
	}

	private bool Send(ulong target, ulong issuer, WorldGenerationMsg generation, string command, string[] args, ulong receiptId) =>
		sender.TrySend(target, NetMsg.GameplayInstruction, new GameplayInstructionMsg
		{
			Generation = generation,
			Name = command,
			Arguments = [.. args],
			Issuer = issuer,
			ReceiptId = receiptId,
		});

	private ConsoleAnswer Apply(string name, string[] args) => game?.TryApply(name, args) == true
		? ConsoleAnswer.Ok($"Applied /{name}.", "travel.applied", name) : Failed(name);

	private static ConsoleAnswer Count(string name, int success, int total) => success == total
		? ConsoleAnswer.Ok($"Applied /{name} for {total} targets.", "travel.group_issued", name, total.ToString(CultureInfo.InvariantCulture))
		: success == 0 ? Failed(name) : ConsoleAnswer.Refused($"Applied /{name} for {success}/{total} targets.", "native.partial",
			name, success.ToString(CultureInfo.InvariantCulture), total.ToString(CultureInfo.InvariantCulture));

	private static ConsoleAnswer Failed(string name) => ConsoleAnswer.Refused($"Could not apply /{name}.", "native.failed", name);
	private static ConsoleAnswer Invalid(string name) => ConsoleAnswer.Refused($"Check /help {name}.", "native.invalid", name);
	private static ConsoleAnswer Unavailable() => ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");
}
