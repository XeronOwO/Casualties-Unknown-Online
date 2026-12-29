using System;
using System.Threading;
using CasualtiesUnknownOnline.Runtime.Configuration;
using Microsoft.Extensions.Options;

namespace CasualtiesUnknownOnline.Runtime.Session.HostRules;

/// <summary>
/// One activation per uninterrupted period of PvP. A projectile remembers the
/// activation at release, so toggling the rule cannot arm an old shot.
/// </summary>
public sealed class PlayerCombatRules : IDisposable, ISessionReset
{
	private readonly ISessionControl _session;
	private readonly AnnouncedHostRules _announced;
	private readonly IDisposable _subscription;
	private long _activation;
	private static long _next = DateTime.UtcNow.Ticks;

	public PlayerCombatRules(ISessionControl session, AnnouncedHostRules announced, IOptionsMonitor<HostRulesOptions> options)
	{
		_session = session;
		_announced = announced;
		_subscription = options.OnChange((value, _) => Set(value.PvpEnabled));
		Set(options.CurrentValue.PvpEnabled);
		_session.SessionEnded += ResetSessionState;
	}

	internal ulong HostActivation => (ulong)Interlocked.Read(ref _activation);

	public ulong Current => !_session.SessionActive || !_session.LocalInWorld ? 0
		: _session.Role == SessionRole.Host ? HostActivation : _announced.PvpActivationId;

	private void Set(bool enabled)
	{
		if (!enabled)
		{
			Interlocked.Exchange(ref _activation, 0);
		}
		else if (HostActivation == 0)
		{
			Interlocked.CompareExchange(ref _activation, Interlocked.Increment(ref _next), 0);
		}
	}

	public void ResetSessionState()
	{
		var last = Interlocked.Read(ref _activation);
		if (last != 0)
		{
			Interlocked.CompareExchange(ref _activation, Interlocked.Increment(ref _next), last);
		}
	}

	public void Dispose()
	{
		_session.SessionEnded -= ResetSessionState;
		_subscription.Dispose();
	}
}
