using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>
/// The per-mod console command surface. Every command — built-in or mod — is an <see cref="ICommandDefinition"/>; this adapter turns one into the registry's
/// entry, keeping the definition itself so completion can ask its parameters' completers and the notion of "what the player may run" stays the declared
/// permission. A command registered here is scoped to one mod id, so Unregister can never remove another mod's command.
/// </summary>
internal sealed class ModConsoleCommandAdapter(
	ConsoleCommandRegistry registry,
	ModManifest manifest,
	SessionService session,
	IEntitySyncControl entities,
	ILogger log,
	CommandReceipts receipts,
	ItemKernelAuthority runFacts,
	ILocalizationService localisation) : IModConsoleCommands
{
	private readonly HashSet<string> _registered = [with(StringComparer.OrdinalIgnoreCase)];

	public bool Register(ICommandDefinition command)
	{
		if (command is null)
		{
			log.LogWarning("[Mods] {ModId} tried to register a null console command — refused.", manifest.Id);
			return false;
		}

		if (!ModCommandPolicy.IsValidName(command.Name))
		{
			log.LogWarning("[Mods] {ModId} tried to register an invalid console command name — refused.", manifest.Id);
			return false;
		}

		foreach (var alias in command.Aliases)
		{
			if (!ModCommandPolicy.IsValidName(alias))
			{
				log.LogWarning("[Mods] {ModId} tried to register /{Name} with the invalid alias '{Alias}' — refused.", manifest.Id, command.Name, alias);
				return false;
			}
		}

		if (!ModPermissionGate.Try(log, manifest, ModPermission.RegisterLocalCommand))
		{
			return false;
		}

		if (command.Permission == CommandPermission.HostOnly
			&& !ModPermissionGate.Try(log, manifest, ModPermission.ExecuteHostAction))
		{
			return false;
		}

		var definition = new CommandDefinition(
			command.Name,
			command.Description,
			command.Permission,
			// The declared permission IS the classification: a definition that declares the cheat family is a cheat verb here too, so the console's
			// completion filter, its help rows and its dispatcher read one field and cannot disagree about which family the command belongs to (the
			// authority asks the gate family for either shape, and this adapter makes the two say the same thing).
			command.Permission == CommandPermission.Cheat ? ConsoleCommandGate.Cheat : ConsoleCommandGate.Open,
			command.Usage,
			[],
			args => Execute(command, args),
			command.Aliases,
			command,
			manifest.Id,
			(requester, args) => Execute(command, args, requester));

		if (!registry.TryAdd(definition, out var error, command.Syntax ?? []))
		{
			log.LogWarning("[Mods] {ModId} console command /{Name} was refused: {Error}.",
				manifest.Id, command.Name, error);
			return false;
		}

		_registered.Add(command.Name);
		foreach (var alias in command.Aliases)
		{
			_registered.Add(alias);
		}

		log.LogInformation("[Mods] {ModId} registered console command /{Name} ({Aliases} alias(es), {Scope}).",
			manifest.Id, command.Name, command.Aliases.Count, command.Scope);
		return true;
	}

	public bool IsRegistered(string name) => _registered.Contains(name);

	public bool Unregister(string name)
	{
		if (!_registered.Contains(name))
		{
			return false;
		}

		var definition = registry.Find(name);
		if (definition is null || !registry.TryRemove(definition.Name))
		{
			return false;
		}

		foreach (var word in definition.Aliases.Concat([definition.Name]).Where(_registered.Contains).ToList())
		{
			_registered.Remove(word);
		}

		log.LogInformation("[Mods] {ModId} unregistered console command /{Name}.", manifest.Id, definition.Name);
		return true;
	}

	public void ConfirmPlayerResult(ulong receiptId, bool applied)
	{
		if (receiptId != 0 && session is { Role: SessionRole.Guest, SessionActive: true, LocalInWorld: true }
			&& ModPermissionGate.HasPermission(manifest, ModPermission.RegisterLocalCommand))
		{
			((ISessionControl)session).SendTo(session.HostSteamId, NetMsg.CommandApplied,
				new CommandAppliedMsg { ReceiptId = receiptId, Applied = applied, ModId = manifest.Id });
		}
	}

	private ConsoleAnswer Execute(ICommandDefinition command, IReadOnlyList<string> args, ulong? requester = null)
	{
		var typed = args.Count > 0 ? args[0] : "/" + command.Name;
		var typedWord = typed.StartsWith("/", StringComparison.Ordinal) ? typed.Substring(1) : typed;
		var alias = string.Equals(typedWord, command.Name, StringComparison.OrdinalIgnoreCase) ? null : typedWord;
		var executor = requester ?? session.LocalSteamId;
		var targets = session.SessionActive && ModPermissionGate.HasPermission(manifest, ModPermission.ReadGameState)
			? CommandPlayerTargets.Read(session, entities, executor) : [];
		var generation = new KernelWorldGenerationSource(runFacts);
		var stamp = generation.Stamp();
		ConsoleAnswer Await(ulong player, ConsoleAnswer success, Func<ulong, bool> send)
		{
			if (command.Scope != CommandScope.HostRelayed || command.Permission != CommandPermission.Cheat
				|| session.Role != SessionRole.Host || player == session.LocalSteamId || !targets.Any(t => t.SteamId == player)
				|| stamp is null || WorldReportGeneration.Relate(generation.Current, stamp) != WorldGenerationRelation.Current
				|| success.Kind != ConsoleAnswerKind.Success || !success.HasText || send is null)
			{
				return ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");
			}
			return receipts.Run(executor, command.Name, stamp, [player], success, (_, id) => send(id), manifest.Id);
		}
		using var assembly = new ModItemAssembly();
		return command.Invoke(new CommandInvocation(
			command.Name,
			alias,
			[.. args.Skip(1)],
			session.LocalSteamId,
			executor,
			targets,
			id => ConsolePlayerName.Capture(session, id).Label(localisation),
			Await,
			ModSessionSnapshot.Capture(session)));
	}

	private sealed class CommandInvocation(
		string name,
		string? alias,
		IReadOnlyList<string> arguments,
		ulong localSteamId,
		ulong requesterSteamId,
		IReadOnlyList<CommandSelectorResolver.Target> targets,
		Func<ulong, string> label,
		Func<ulong, ConsoleAnswer, Func<ulong, bool>, ConsoleAnswer> wait,
		ISessionInfo session) : ICommandInvocation
	{
		public string Name { get; } = name;

		public string? Alias { get; } = alias;

		public IReadOnlyList<string> Arguments { get; } = arguments;

		public ulong LocalSteamId { get; } = localSteamId;

		public ulong RequesterSteamId { get; } = requesterSteamId;

		public IReadOnlyList<ulong> ResolvePlayers(string selector) => CommandSelectorResolver.Resolve(selector, targets);

		public string? PlayerName(ulong steamId) => targets.Any(t => t.SteamId == steamId) ? label(steamId) : null;

		public ConsoleAnswer AwaitPlayer(ulong steamId, ConsoleAnswer success, Func<ulong, bool> send) => wait(steamId, success, send);

		public ISessionInfo Session { get; } = session;
	}
}
