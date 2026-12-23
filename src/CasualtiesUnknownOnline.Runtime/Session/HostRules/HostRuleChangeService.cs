using System;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.HostRules;

/// <summary>
/// The console <c>/gamerule</c> verb's write path: the host writes its own config entry
/// and answers with the value the entry holds afterwards; a member sends the request and
/// its answer arrives on the wire.
///
/// <para>
/// A rule is the HOST's own switch (decision 263), so the host is the only writer. A
/// member's local entry is overridden by the host's announced set, so a local write would
/// look applied and do nothing — the request/answer pair exists instead of that lie. The
/// host judges the member's request against the same two rulings every cheat verb reads
/// (<see cref="IMemberCommandRules"/>: the switch, then the roster) and the same value
/// grammar the member's own console ran, then writes through the same
/// <see cref="IHostRulesEditor"/> the Admin page and the host's own verb use. Every writer
/// ends at the config entry, so decision 263's change edge announces the new set to every
/// member exactly once.
/// </para>
///
/// <para>
/// The answer is the value IN FORCE, read back from <see cref="IHostRules"/> after the
/// write: the config layer may clamp or refuse a write underneath the editor, and an
/// answer that repeated the requested value would then claim a change the config does not
/// hold. The log line and the console sentence carry the same facts (the actor, the rule,
/// the value written and the value in force). The actor crosses the answer boundary as an
/// identity argument, so each reading client resolves it using its own roster and language.
/// </para>
/// </summary>
internal sealed class HostRuleChangeService(
	ISessionControl session,
	IHostRules hostRules,
	IHostRulesEditor editor,
	IMemberCommandRules memberRules,
	PacketSender sender,
	ILocalizationService localization,
	ILogger<HostRuleChangeService> log) : IHostRuleChangeControl
{
	private readonly ISessionControl _session = session;
	private readonly IHostRules _hostRules = hostRules;
	private readonly IHostRulesEditor _editor = editor;
	private readonly IMemberCommandRules _memberRules = memberRules;
	private readonly PacketSender _sender = sender;
	private readonly ILocalizationService _localization = localization;
	private readonly ILogger<HostRuleChangeService> _log = log;

	public event Action<HostRuleChangeResultMsg>? Answered;

	/// <summary>
	/// A refusal whose ground this host can state, as the answer part the member's console renders: the key plus the values it
	/// needs. The sentence stays on the outcome for the host's log and as the fallback. It is defined here, above every caller,
	/// because the localization census finds a helper by its first textual occurrence and a call site would shadow the body.
	/// </summary>
	private ConsoleAnswer RefuseByRule(string labelKey, string reason, params string[] args)
	{
		_log.LogWarning("[Rules] refused: {Reason} (the member reads: {Line})", reason, _localization.Format(labelKey, args));
		return ConsoleAnswer.Refused(reason, labelKey, args);
	}

	/// <inheritdoc />
	public ConsoleAnswer Change(HostRuleId rule, string canonicalValue)
	{
		var row = HostRuleCensus.Of(rule);
		if (_session.Role == SessionRole.Guest)
		{
			_sender.Send(_session.HostSteamId, NetMsg.HostRuleChangeRequest, new HostRuleChangeRequestMsg
			{
				Rule = (int)rule,
				Value = canonicalValue,
			});
			_log.LogInformation("[Rules] {Actor} asked the host to set {Rule} = {Value}; the answer will print where the verb was typed.",
				_session.LocalSteamId, row.Name, canonicalValue);
			return ConsoleAnswer.Silent;
		}

		if (_session.Role != SessionRole.Host)
		{
			// The console's cheat gate refuses this before the verb runs; this arm is the
			// invariant made observable rather than a second permission rule (a process with
			// no host role has no config entry to write on anyone's behalf).
			_log.LogWarning("[Rules] /gamerule {Rule} = {Value} reached the write path in role {Role} — nothing was written.",
				row.Name, canonicalValue, _session.Role);
			return ConsoleAnswer.Refused("No active session.", "cheat.refused.no_session", "gamerule");
		}

		return Apply(_session.LocalSteamId, row, canonicalValue);
	}

	/// <inheritdoc />
	public void HandleRequest(ulong sender, HostRuleChangeRequestMsg msg)
	{
		// Role and session only: a rule write needs no world, and the host's own verb applies in
		// exactly the same states. A world guard here would silently swallow a member's request in
		// the lobby or between runs — the one thing this family's answers exist to prevent.
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		if (!_memberRules.CheatVerbsOpenToMembers)
		{
			RefuseRequest(sender, msg, RefuseByRule("rules.answer.refused_switch_off", "the host's cheat switch (AllowMemberCheatVerbs) is off, so no member may run /gamerule."));
			return;
		}

		if (!_memberRules.AllowsCheatVerb(sender))
		{
			RefuseRequest(sender, msg, RefuseByRule("rules.answer.refused_not_in_roster", "the host's cheat roster does not name you, so /gamerule cannot land. The host grants it with /op."));
			return;
		}

		if (!Enum.IsDefined(typeof(HostRuleId), (HostRuleId)msg.Rule))
		{
			SendAnswer(sender, RefuseByRule("rules.answer.refused_unknown_rule", $"Unknown game rule id {msg.Rule}.", msg.Rule.ToString(CultureInfo.InvariantCulture)));
			return;
		}

		SendAnswer(sender, Apply(sender, HostRuleCensus.Of((HostRuleId)msg.Rule), msg.Value));
	}

	/// <inheritdoc />
	public void FireAnswered(HostRuleChangeResultMsg msg)
	{
		if (_session.Role != SessionRole.Guest)
		{
			_log.LogWarning("[Rules] a change answer arrived while this process is {Role} — dropped.", _session.Role);
			return;
		}

		Answered?.Invoke(msg);
	}

	/// <summary>
	/// The host's one write: re-parse the value with the rule's own grammar, require the
	/// canonical form the request claims, write through the editor, then read the rule back
	/// from the surface in force and answer THAT. Shared by the host's own console and a
	/// member's request, so the two paths can never answer differently.
	/// </summary>
	private ConsoleAnswer Apply(ulong actor, HostRuleCensus.Row row, string value)
	{
		if (!HostRuleValueText.TryParse(row, value, out var canonical, out var error))
		{
			_log.LogWarning("[Rules] {Actor} -> {Rule} refused: {Reason}", actor, row.Name, error);
			return HostRuleValueText.RefuseValue(row, value, error);
		}

		if (!string.Equals(canonical, value, StringComparison.Ordinal))
		{
			var reason = $"'{value}' is not the canonical form of {row.Name}.";
			_log.LogWarning("[Rules] {Actor} -> {Rule} refused: {Reason}", actor, row.Name, reason);
			return RefuseByRule("rules.answer.refused_not_canonical", $"Game rule {row.Name}: {reason}", row.Name, value);
		}

		if (!_editor.TrySet(row.Id, canonical, out var refusal))
		{
			_log.LogWarning("[Rules] {Actor} -> {Rule} could not write {Value}: {Reason}", actor, row.Name, canonical, refusal);
			return RefuseByRule("rules.answer.refused_write", $"Game rule {row.Name} was not changed: {refusal}", row.Name);
		}

		var inForce = HostRuleValueText.Describe(HostRuleSet.From(_hostRules), row);
		if (!string.Equals(inForce, canonical, StringComparison.Ordinal))
		{
			// The entry did not keep what it was given (a config-layer clamp). The answer below
			// names what it really holds; this line is the operator's half of the same fact.
			_log.LogWarning("[Rules] {Actor} wrote {Rule} = {Written} but the entry holds {InForce}; the answer names the value in force.",
				actor, row.Name, canonical, inForce);
		}

		_log.LogInformation("[Rules] {Actor} set {Rule} = {Written}; the entry now holds {InForce}.", actor, row.Name, canonical, inForce);
		var actorName = ConsolePlayerName.Capture(_session, actor).Label(_localization);
		return ConsoleAnswer.Ok($"Game rule {row.Name} is now set to: {inForce}. (by {actorName})", "rules.answer.now", row.Name, inForce,
			actor.ToString(CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// A request refused BEFORE the value is judged — the host's two cheat rulings. The answer is the one
	/// <see cref="Apply"/> would have produced, so a refusal reads the same wherever it was decided.
	/// </summary>
	private void RefuseRequest(ulong requester, HostRuleChangeRequestMsg request, ConsoleAnswer refusal)
	{
		_log.LogWarning("[Rules] request from {Requester} for rule {Rule} refused.", requester, request.Rule);
		SendAnswer(requester, refusal);
	}

	/// <summary>
	/// Send the answer to the requester. The APPLIED case is logged where the write happened;
	/// this is only the transport, so the same sentence is not logged twice.
	/// </summary>
	private void SendAnswer(ulong requester, ConsoleAnswer outcome) =>
		_sender.Send(requester, NetMsg.HostRuleChangeResult, new HostRuleChangeResultMsg
		{
			Applied = outcome.Kind == ConsoleAnswerKind.Success,
			Answer = outcome.Text ?? string.Empty,
			// The answer as catalogue keys: the member's console renders them in the member's own language.
			Parts = [new ConsoleAnswerPartMsg { Key = outcome.Key!, Args = [.. outcome.Args ?? []] }],
		});
}
