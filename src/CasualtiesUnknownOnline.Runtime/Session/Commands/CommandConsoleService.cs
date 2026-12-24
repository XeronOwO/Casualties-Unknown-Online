using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session.Chat;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Permissions;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The local in-game command/chat console. Commands are registered once at
/// construction from <see cref="ConsoleCommandAttribute"/>-marked methods into
/// an immutable command registry, parsed from a slash-prefixed line, gated by a
/// role permission, executed on this side, and answered into a bounded output
/// buffer. Non-command lines are forwarded to the existing text-chat domain so
/// the same input surface doubles as the reworked chat UI.
/// Local history never travels. A HostRelayed definition uses the mod relay;
/// host-only commands are enforced before their handlers run.
/// </summary>
internal sealed class CommandConsoleService : ICommandControl, ICommandCompletionSource, ICommandArgumentSuggestions, ISessionReset, IConsoleLineSink
{
	private const int MaxLines = 200;

	private readonly IChatControl _chat;
	private readonly ConsoleHistory _history;
	private readonly ConsoleActivityLog _activity;
	private readonly ISessionControl _session;
	private readonly IPlayerInteractionControl _playerInteraction;
	private readonly ITimeSource _time;
	private readonly ILogger<CommandConsoleService> _log;
	private readonly ConsoleCommandRelay _consoleRelay;
	private readonly ConsoleReportWriter _reports;
	private readonly CheatPermissions _cheatRoster;
	private readonly CheatVerbGate _cheatVerbs;
	private readonly IHostRules _hostRuleValues;
	private readonly List<ConsoleLine> _lines = [];
	internal event Action<ConsoleLine>? LineAdded;
	private readonly ConsoleCommandRegistry _commands;
	private readonly CommandConsoleCompletion _completion;
	private readonly WorldCommandCompletion _worldInput;
	private readonly ConsoleCommandAuthority _authority;
	private readonly IWorldSaveControl _saves;
	private readonly WorldRestoreAudit _restoreAudit;
	private readonly IStartingSupplyControl _startingSupplies;
	private readonly ItemStateSettlement _itemStateSettlement;
	private readonly IWorldSummonControl _worldSummon;
	private readonly IHealResetControl _healReset;
	private readonly AnnouncedHostRules _hostRules;
	private readonly IHostRuleChangeControl _hostRuleChanges;
	private readonly ILocalizationService? _localization;

	public CommandConsoleService(
		IChatControl chat,
		ConsoleHistory history,
		ConsoleActivityLog activity,
		ISessionControl session,
		IHostBanService hostBans,
		IPlayerInteractionControl playerInteraction,
		IEntitySyncControl entities,
		IKernelItemFacts kernelItems,
		IHostRules hostRuleSurface,
		IHostRuleChangeControl hostRuleChanges,
		ITimeSource time,
		ILogger<CommandConsoleService> log,
		ConsoleCommandRegistry commandRegistry,
		IResourceLocationCatalog resourceLocations,
		ModContentResourceLocationSource modContent,
		IWorldSaveControl worldSaves,
		WorldRestoreAudit restoreAudit,
		IStartingSupplyControl startingSupplies,
		ILocalItemAccess localItems,
		IItemControl itemControl,
		IItemStateLanguage itemStateLanguage,
		ItemStateSettlement itemStateSettlement,
		IWorldSummonControl worldSummon,
		IHealResetControl healReset,
		ILocalBodyKill localBodyKill,
		AnnouncedHostRules hostRules,
		AnnouncedCheatPermissions cheatPermissions,
		CheatPermissions cheatRoster,
		ICheatPermissionAnnouncement cheatAnnouncement,
		IWorldControl world,
		IEnumerable<IConsoleCommandGroup> groups,
		ConsoleCommandAuthority authority,
		ItemDataTargets itemTargets,
		CommandRelayHub relayHub,
		ISpectatorControl? spectator = null,
		ILocalizationService? localization = null,
		IWorldCommandView? worldView = null,
		ICommandBlockAccess? blockAccess = null)
	{
		_chat = chat;
		_history = history;
		_activity = activity;
		_session = session;
		// The member↔host seam: this side answers what it can run and prints what comes back; the mod domain owns the frames.
		_consoleRelay = new ConsoleCommandRelay(relayHub, commandRegistry, this, RefuseCheatFor, log);
		_reports = new ConsoleReportWriter(this, session);
		relayHub.RunOnHost = _consoleRelay.AnswerOnHost;
		relayHub.Arrived = (_, outcome) => _consoleRelay.Print(outcome);
		_playerInteraction = playerInteraction;
		_time = time;
		_log = log;
		_commands = commandRegistry;
		_saves = worldSaves;
		_restoreAudit = restoreAudit;
		_startingSupplies = startingSupplies;
		_itemStateSettlement = itemStateSettlement;
		_worldSummon = worldSummon;
		_healReset = healReset;
		_hostRules = hostRules;
		_hostRuleChanges = hostRuleChanges;
		_cheatRoster = cheatRoster;
		_cheatVerbs = new CheatVerbGate(session, _hostRules, cheatPermissions, log);
		_hostRuleValues = hostRuleSurface;
		_localization = localization;
		_chat.MessageReceived += OnChatLine;
		_chat.PrivateSendFailed += OnPrivateSendFailed;
		_session.SessionEnded += ResetSessionState;
		_reports.Attach(_saves, _restoreAudit, _startingSupplies, _itemStateSettlement, _playerInteraction, _worldSummon, _healReset, _hostRuleChanges);

		// This class's own verbs plus every group the container hands over: the attribute scan is the
		// registry's, and the LIST lives in ConsoleComposition, so a new verb family is one registration
		// there and never an edit here.
		_commands.AddBuiltIns(this);
		foreach (var group in groups)
		{
			_commands.AddBuiltIns(group);
		}
		// The item-data family's two verb groups share one gate and one target
		// resolver: /data writes this client's own item, /give makes a new one, and
		// both answer the same cheat rulings and the same selector verdict.
		_authority = authority;
		var targets = itemTargets;
		// The completion side is its own collaborator (this class is at the aggregate-size gate): it owns
		// the contextual sources and asks the same authority predicate the dispatcher and /help use.
		_worldInput = new WorldCommandCompletion(worldView, blockAccess);
		_completion = new CommandConsoleCompletion(
			_commands, session, hostBans, resourceLocations, modContent, _authority, _cheatVerbs,
			kernelItems, itemStateLanguage, targets, new(() => CommandPlayerTargets.Read(session, entities)), hostRuleSurface, log, localization, _worldInput);
		AddKeyedLine("console.ready", "CUO command console ready. Type /help for available commands, or just type to chat.", ConsoleLineKind.Info);
	}

	public IReadOnlyList<ConsoleLine> Lines => _lines;

	public IReadOnlyList<ConsoleLine> Activity => _activity.Lines;

	/// <summary>
	/// The command metadata projection for the UI, filtered by the same authority the suggestions use: a
	/// surface that renders this list must not name a command the caller cannot run, or the list becomes the
	/// leak the completion filter closes. A hidden command typed in full still reaches its handler.
	/// </summary>
	public IReadOnlyList<CommandSpec> Commands => [.. _commands.All.Where(_authority.MayRun).Select(command => command.ToSpec(_localization))];

	/// <summary>Whether CUO owns a command word, including aliases hidden from this caller by permission.</summary>
	internal bool OwnsCommandName(string name) => _commands.Find(name) is not null;

	public IReadOnlyList<CommandSuggestion> Suggest(string input) => _completion.Suggest(input);

	public IReadOnlyList<CommandSuggestion> Suggest(CommandArgumentKind kind, string prefix) => _completion.Suggest(kind, prefix);

	public CommandHint? GetHint(string input, int? cursor = null) => _completion.GetHint(input, cursor);

	public bool TryExecute(string input)
	{
		if (string.IsNullOrWhiteSpace(input))
		{
			return false;
		}

		var text = input.TrimStart();
		if (text.StartsWith("/", StringComparison.Ordinal))
		{
			return ExecuteCommand(text.Substring(1));
		}

		if (!_chat.TrySend(text, out var failed))
		{
			if (ChatPolicy.IsValid(text.TrimEnd()))
			{
				AddKeyedLine("console.chat.not_sent", "Message not sent. Check your connection.", ConsoleLineKind.Error);
			}
			else
			{
				PrintRefusal(PrivateChatCommands.InvalidMessage());
			}

			return false;
		}

		if (failed > 0)
		{
			AddKeyedLine("console.chat.partial", $"Could not send to {failed} players.", ConsoleLineKind.Error,
				failed.ToString(CultureInfo.InvariantCulture));
		}

		return true;
	}

	public void Clear()
	{
		_lines.Clear();
		_activity.Clear();
		_log.LogDebug("[Command] console output cleared.");
	}

	public void Dispose()
	{
		_chat.MessageReceived -= OnChatLine;
		_chat.PrivateSendFailed -= OnPrivateSendFailed;
		_session.SessionEnded -= ResetSessionState;
		_reports.Detach();
	}

	private bool ExecuteCommand(string commandLine)
	{
		var spans = CommandLineTokenizer.Tokenize(commandLine);
		if (spans.Count == 0)
		{
			AddKeyedLine("console.command.empty", "Empty command.", ConsoleLineKind.Error);
			return false;
		}

		var name = spans[0].Unquoted;
		var command = FindCommand(name);
		if (command is null)
		{
			AddKeyedLine("console.command.unknown", $"Unknown command '{name}'. Type /help for available commands.", ConsoleLineKind.Error, name);
			return false;
		}

		// The declaration half of the authority is enforced here, before the handler runs. The cheat half
		// deliberately is NOT: a gated verb must reach its handler, which runs its own grammar and then the
		// gate, so the refusal it prints is the family's own (and typing a hidden command is still refused
		// by name rather than as unknown).
		if (command.Permission == CommandPermission.HostOnly && _session.Role != SessionRole.Host)
		{
			AddKeyedLine("console.command.host_only", ConsoleCommandAuthority.HostOnlyRefusal, ConsoleLineKind.Error);
			return false;
		}

		// The cheat family's two rulings, on the side that typed the line: a member whose host has the switch closed or who is not on the roster learns it here, before
		// anything is sent or applied (user direction 2026-10-30: a declared cheat command is gated, never silently run).
		if (command.Permission == CommandPermission.Cheat && _cheatVerbs.TryRefuse(command.Name, out var cheatRefusal))
		{
			PrintRefusal(cheatRefusal);
			return false;
		}

		if (!command.TryBind(commandLine, spans, out var tokens))
		{
			var usage = CommandDescriptions.UsageOf(_localization, command);
			AddKeyedLine("console.hint.usage", $"Usage: {usage}", ConsoleLineKind.Error, usage);
			return command.Name != "msg";
		}

		// A member's HostRelayed command runs on the HOST: this line goes over the wire, and the answer prints here when it arrives (user direction 2026-10-30:
		// a declared non-local command is declared, gated and run by the host, never silently run locally).
		if (!_worldInput.ExpandCursor(command.Name, ref tokens))
		{
			AddKeyedLine("travel.cursor_unavailable", "Point to a cell inside the current layer.", ConsoleLineKind.Error);
			return true;
		}

		if (_consoleRelay.TrySend(command, tokens, _session.Role == SessionRole.Host))
		{
			return true;
		}

		try
		{
			// The handler says what its answer IS: a refusal prints in the error colour, so a verb that answers
			// "unknown rule" or "not permitted" reads as one instead of as a completed action.
			var answer = command.Answer(tokens);
			if (answer.HasText)
			{
				// An answer that names its catalogue key is printed in the client's own language; one that does not keeps its
				// sentence (the log, the fallback, and every answer assembled from free data).
				var kind = answer.Kind == ConsoleAnswerKind.Refusal ? ConsoleLineKind.Error : ConsoleLineKind.Success;
				if (answer.HasParts)
				{
					foreach (var part in answer.Parts!)
					{
						AddKeyedLine(part.Key, answer.Text!, kind, [.. part.Args]);
					}

					return true;
				}

				if (answer.Key is { } key)
				{
					var args = answer.Args ?? [];
					if (key == "console.hint.usage" && args.Count == 0)
					{
						args = [CommandDescriptions.UsageOf(_localization, command)];
					}

					AddKeyedLine(key, answer.Text!, kind, [.. args]);
				}
				else
				{
					AddLine(answer.Text!, kind);
				}
			}

			// A private line has no history entry. Leave a refused message in the editor for correction.
			return command.Name != "msg" || answer.Kind != ConsoleAnswerKind.Refusal;
		}
		catch (Exception ex)
		{
			_log.LogError(ex, "[Command] {Name} threw while executing.", command.Name);
			AddKeyedLine("console.command.failed", $"Command /{command.Name} failed. See the log for details.", ConsoleLineKind.Error, command.Name);
			return command.Name != "msg";
		}
	}

	[ConsoleCommand("help", "List available commands or show one command's usage.", CommandPermission.Anyone, "/help [command]", CommandArgumentKind.CommandName, Aliases = new[] { "?" })]
	private ConsoleAnswer Help(IReadOnlyList<string> args)
	{
		if (args.Count < 2)
		{
			return ConsoleAnswer.Ok(HelpText());
		}

		var command = FindCommand(args[1]);
		if (command is null)
		{
			return ConsoleAnswer.Refused($"Unknown command '{args[1]}'. Type /help for available commands.", "console.command.unknown", args[1]);
		}

		// A command this caller may not run answers the refusal it would meet, not "unknown": the console
		// must not teach a word by help and then pretend it does not exist. The list above hides the same
		// commands, so a player who reads /help never learns one the console would refuse.
		return _authority.TryRefusal(command)
			?? ConsoleAnswer.Ok($"/{command.Name} — {command.Description}\nUsage: {command.Usage}", "console.help.command",
				command.Name, CommandDescriptions.Of(_localization, command), CommandDescriptions.UsageOf(_localization, command));
	}

	private static IReadOnlyList<CommandSyntax> HistorySyntax { get; } = [new(CommandArgument.Literal(ConsoleHistory.ClearWord).Optional())];

	[ConsoleCommand("history", "Show recent local commands or clear input history.", CommandPermission.Anyone, "/history [clear]", Syntax = nameof(HistorySyntax))]
	private ConsoleAnswer History(IReadOnlyList<string> args)
	{
		if (args.Count == 2)
		{
			return _history.Clear()
				? ConsoleAnswer.Ok("Input history cleared.", "console.history.cleared")
				: ConsoleAnswer.Refused("Input history cleared in memory only. The local file could not be cleared.", "console.history.write_failed");
		}

		var count = 0;
		foreach (var line in _history.Entries.Where(line => line.StartsWith("/", StringComparison.Ordinal)))
		{
			AddHistoryLine(line);
			count++;
		}

		return count == 0 ? ConsoleAnswer.Ok("No commands in history.", "console.history.empty") : ConsoleAnswer.Silent;
	}

	[ConsoleCommand("clear", "Clear the console output.", CommandPermission.Anyone, "/clear")]
	private ConsoleAnswer ClearCommand(IReadOnlyList<string> _)
	{
		Clear();
		return ConsoleAnswer.Silent;
	}

	[ConsoleCommand("players", "List current session members.", CommandPermission.Anyone, "/players", Aliases = new[] { "list" })]
	private ConsoleAnswer Players(IReadOnlyList<string> _)
	{
		var builder = new StringBuilder();
		var local = PlayerName(_session.LocalSteamId);
		builder.Append(_localization?.Format("players.answer.local", local, RoleLabel()) ?? $"Local: {local} ({_session.Role})");
		foreach (var member in _session.Members)
		{
			builder.Append('\n');
			builder.Append(PlayerName(member.SteamId));

			var ping = member.RttMs < 0f ? _localization?.T("common.no_ping") ?? "no ping yet" : $"{member.RttMs:F0} ms";
			builder.Append("  ").Append(_localization?.T(member.Handshaken ? "member.status_handshake" : "member.status_no_handshake") ?? member.Handshaken.ToString());
			builder.Append("  ").Append(_localization?.T(member.InWorld ? "member.status_in_world" : "member.status_menu") ?? member.InWorld.ToString());
			builder.Append("  ").Append(ping);
		}

		return ConsoleAnswer.Ok(builder.ToString());
	}

	[ConsoleCommand("rtt", "Show the last measured round-trip time.", CommandPermission.Anyone, "/rtt")]
	private ConsoleAnswer Rtt(IReadOnlyList<string> _)
	{
		return _session.LastRttMs < 0f
			? ConsoleAnswer.Ok("No ping measured yet.", "players.answer.no_rtt")
			: ConsoleAnswer.Ok($"Last RTT: {_session.LastRttMs:F0} ms", "players.answer.rtt", _session.LastRttMs.ToString("F0", CultureInfo.InvariantCulture));
	}

	private string RoleLabel() => _session.Role switch
	{
		SessionRole.Host => _localization?.T("common.role_host") ?? "Host",
		SessionRole.Guest => _localization?.T("common.role_guest") ?? "Guest",
		_ => _localization?.T("common.role_none") ?? "None",
	};

	private string PlayerName(ulong id) => ConsolePlayerName.Capture(_session, id).Label(_localization);

	[ConsoleCommand("whoami", "Show your name, role, host and session state.", CommandPermission.Anyone, "/whoami")]
	private ConsoleAnswer WhoAmI(IReadOnlyList<string> _)
	{
		var local = PlayerName(_session.LocalSteamId);
		var role = RoleLabel();
		var host = _session.HostSteamId == 0 ? _localization?.T("common.none") ?? "None" : PlayerName(_session.HostSteamId);
		var state = _localization?.T(_session.SessionActive ? "common.active" : "common.idle") ?? (_session.SessionActive ? "Active" : "Idle");
		return ConsoleAnswer.Ok($"{local} ({role})  Host: {host}  Session: {state}", "console.answer.session_facts", role, local, host, state);
	}

	private void OnPrivateSendFailed(ulong recipient)
	{
		var peer = PlayerName(recipient);
		AddKeyedLine("console.chat.failed", $"Could not deliver your private message to {peer}.", ConsoleLineKind.Error, peer);
	}

	private void OnChatLine(ChatLine line)
	{
		if (line.RecipientSteamId != 0)
		{
			var outgoing = line.SenderSteamId == _session.LocalSteamId;
			var peer = PlayerName(outgoing ? line.RecipientSteamId : line.SenderSteamId);
			if (outgoing)
			{
				AddKeyedLine("console.chat.outgoing", $"[To {peer}] {line.Text}", ConsoleLineKind.Private, peer, line.Text);
			}
			else
			{
				AddKeyedLine("console.chat.incoming", $"[From {peer}] {line.Text}", ConsoleLineKind.Private, peer, line.Text);
			}

			return;
		}

		if (line.SenderSteamId == _session.LocalSteamId)
		{
			AddKeyedLine("console.chat.self", $"You: {line.Text}", ConsoleLineKind.Info, line.Text);
			return;
		}

		var sender = PlayerName(line.SenderSteamId);
		AddKeyedLine("console.chat.public", $"{sender}: {line.Text}", ConsoleLineKind.Info, sender, line.Text);
	}

	/// <summary>
	/// The cheat family's judgement for ONE player: the host's switch and roster, asked about a member the host is acting for (a relayed command) or about the local
	/// player (the line typed here). Null means the family admits them; a refusal names its ground, so the operator learns whether to ask for the switch or a grant.
	/// </summary>
	private ConsoleAnswer? RefuseCheatFor(ulong member, string command)
	{
		if (_session.Role == SessionRole.Host && member == _session.LocalSteamId)
		{
			return null;
		}

		if (!_session.SessionActive)
		{
			return ConsoleAnswer.Refused("No active session — a cheat verb needs one. Nothing was done here.", "cheat.refused.no_session", command);
		}

		if (!_hostRuleValues.AllowMemberCheatVerbs)
		{
			return ConsoleAnswer.Refused(
				$"The host's cheat switch is off, so members cannot use /{command}.",
				"cheat.refused.switch_closed", command);
		}

		return _cheatRoster.IsGranted(member)
			? null
			: ConsoleAnswer.Refused(
				"Refused: the host's cheat roster does not name you, so this command cannot land. The host grants it with /op. Nothing was done here.",
				"cheat.refused.not_on_roster", command);
	}

	/// <summary>Prints a keyed refusal in the error colour: the cheat family's grounds reach the operator as the family's own sentences.</summary>
	private void PrintRefusal(ConsoleAnswer answer)
	{
		var args = new string[answer.Args?.Count ?? 0];
		for (var index = 0; index < args.Length; index++)
		{
			args[index] = answer.Args![index];
		}

		if (answer.Key is not { } key)
		{
			// An answer with no key is still printed: the cheat family always keys its grounds, and this branch keeps a future one from blanking the line.
			AddLine(answer.Text ?? string.Empty, ConsoleLineKind.Error, notifiable: true);
			return;
		}

		AddKeyedLine(key, answer.Text ?? string.Empty, ConsoleLineKind.Error, args);
	}

	private CommandDefinition? FindCommand(string name)
	{
		if (name.StartsWith("/", StringComparison.Ordinal))
		{
			name = name.Substring(1);
		}

		return _commands.Find(name);
	}

	public void ResetSessionState()
	{
		_lines.Clear();
		AddKeyedLine("console.session_ended", "Session ended.", ConsoleLineKind.Info);
	}

	private void AddLine(string text, ConsoleLineKind kind) => AddLine(text, kind, notifiable: true);

	/// <summary>Keep both the catalogue key and the fallback for a client missing the entry.</summary>
	void IConsoleLineSink.AddKeyedLine(string key, string text, ConsoleLineKind kind, params string[] args) =>
		AddKeyedLine(key, text, kind, args);

	void IConsoleLineSink.AddKeyedLine(string key, string text, ConsoleLineKind kind, ConsoleLineArguments arguments) =>
		AppendKeyed(key, text, kind, true, [], arguments);

	void IConsoleLineSink.AddKeyedHistoryLine(string key, string text, params string[] args) =>
		AppendKeyed(key, text, ConsoleLineKind.Info, false, args);

	private void AddKeyedLine(string key, string text, ConsoleLineKind kind, params string[] args) =>
		AppendKeyed(key, text, kind, true, args);

	private void AppendKeyed(string key, string text, ConsoleLineKind kind, bool notifiable, string[] args,
		ConsoleLineArguments? arguments = null)
	{
		arguments ??= ConsolePlayerName.Bind(_session, key, ref args);
		var line = new ConsoleLine(kind, text, _time.UtcNowTicks, notifiable, key, args.Length == 0 ? null : args) { LocalizedArgs = arguments };
		string Lookup(string term) => _localization?.T(term) ?? (LocalizationCatalog.English.TryGetValue(term, out var value) ? value : term);
		Append(line with { Text = line.Render(Lookup(key), Lookup) });
	}

	/// <summary>
	/// A line that belongs in the HISTORY only: the closed console does not announce
	/// it, because it is one item of a report whose headline already did (see
	/// <see cref="ConsoleLine.Notifiable"/>).
	/// </summary>
	private void AddHistoryLine(string text) => AddLine(text, ConsoleLineKind.Info, notifiable: false);

	void IConsoleLineSink.AddLine(string text, ConsoleLineKind kind, bool notifiable) => AddLine(text, kind, notifiable);

	private void AddLine(string text, ConsoleLineKind kind, bool notifiable) =>
		Append(new ConsoleLine(kind, text, _time.UtcNowTicks, notifiable));

	private void Append(ConsoleLine line)
	{
		_lines.Add(line);
		if (_lines.Count > MaxLines)
		{
			_lines.RemoveAt(0);
		}

		LineAdded?.Invoke(line);
	}

	private string HelpText()
	{
		var names = new List<string>(_commands.All.Count);
		foreach (var command in _commands.All)
		{
			if (_authority.MayRun(command))
			{
				names.Add($"/{command.Name} — {CommandDescriptions.Of(_localization, command)}");
			}
		}

		return string.Join("\n", names);
	}
}
