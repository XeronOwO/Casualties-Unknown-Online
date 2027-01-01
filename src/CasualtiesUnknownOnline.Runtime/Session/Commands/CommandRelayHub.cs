using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The member↔host seam for console commands that declared <see cref="CommandScope.HostRelayed"/>.
/// </summary>
/// <remarks>
/// The two halves live in different domains (the console owns definitions and answers, the mod domain owns the request/result frames), and neither may
/// reference the other — the session container would get a cycle. This hub is the mediator: each half sets the slot it owns at construction and calls the
/// other half's slot through it. A request id is allocated here, so a member can have several relayed commands in flight and each answer finds its way back
/// to the line that asked for it.
/// </remarks>
public sealed class CommandRelayHub(ITimeSource time, ISessionControl session)
{
	internal CommandFeedback Feedback { get; } = new(session);
	internal event Action<long>? Expiring;

	internal readonly record struct Route(string ModId, string Name, string? Alias = null);

	private readonly Dictionary<uint, (Route Route, long DeadlineMs)> _pending = [];
	private uint _nextRequestId = 1;

	/// <summary>Set by the mod domain: send the request frame to the host. Null until the mod domain is constructed.</summary>
	internal Func<uint, Route, IReadOnlyList<string>, bool>? Send { get; set; }

	/// <summary>Set by the console on the HOST: run a relayed definition for <c>requester</c> and answer it.</summary>
	internal Func<Route, IReadOnlyList<string>, ulong, ConsoleAnswer?>? RunOnHost { get; set; }

	/// <summary>Set by the console on a MEMBER: an answer for a request this console sent has arrived.</summary>
	internal Action<string, CommandRelayOutcome>? Arrived { get; set; }

	/// <summary>Register before sending: a loopback reply can arrive inside the send call.</summary>
	internal bool Submit(Route route, IReadOnlyList<string> arguments)
	{
		if (Send is null || _pending.Count >= ModCommandPolicy.MaxPendingRequests)
		{
			return false;
		}

		var requestId = _nextRequestId++;
		_pending.Add(requestId, (route, time.NowMs + ModCommandPolicy.CommandRequestTimeoutMs));
		if (Send(requestId, route, arguments))
		{
			return true;
		}

		_pending.Remove(requestId);
		return false;
	}

	/// <summary>
	/// Answers a request that arrived from a member. Returns false when this side has no host runner (a member that somehow received a request).
	/// </summary>
	internal bool AnswerOnHost(Route route, IReadOnlyList<string> arguments, ulong requester, out ConsoleAnswer answer)
	{
		var runner = RunOnHost;
		if (runner?.Invoke(route, arguments, requester) is { } produced)
		{
			answer = produced;
			return true;
		}

		answer = ConsoleAnswer.Refused($"the host does not run '/{route.Name}'", "console.command.relay_not_hosted", route.Name);
		return false;
	}

	/// <summary>Hands a result frame's answer to the console that asked for it, in the requester's own language.</summary>
	internal void Deliver(uint requestId, string modId, string name, CommandRelayOutcome outcome)
	{
		if (!_pending.TryGetValue(requestId, out var pending) || pending.Route.ModId != modId || pending.Route.Name != name)
		{
			return;
		}

		if (time.NowMs >= pending.DeadlineMs)
		{
			Timeout(requestId);
			return;
		}

		_pending.Remove(requestId);
		Arrived?.Invoke(name, outcome);
	}

	internal void Expire(long nowMs)
	{
		Expiring?.Invoke(nowMs);
		List<uint>? expired = null;
		foreach (var entry in _pending)
		{
			if (nowMs >= entry.Value.DeadlineMs)
			{
				(expired ??= []).Add(entry.Key);
			}
		}

		if (expired is null)
		{
			return;
		}

		foreach (var id in expired)
		{
			Timeout(id);
		}
	}

	private void Timeout(uint requestId)
	{
		if (_pending.Remove(requestId, out var pending))
		{
			var name = pending.Route.Name;
			Arrived?.Invoke(name, new CommandRelayOutcome(true, $"No reply to /{name} from the host. It may already have run.",
				[new ConsoleAnswerPart("console.command.relay_timeout", name)]));
		}
	}

	/// <summary>Forgets every pending answer — a session ended, so no result can arrive for them.</summary>
	internal void Reset() => _pending.Clear();
}
