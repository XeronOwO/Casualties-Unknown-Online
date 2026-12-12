using System;
using System.Collections.Generic;
using System.Diagnostics;
using CasualtiesUnknownOnline.Runtime.Networking;
using HarmonyLib;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>Shapes outbound IP payloads only when the separately installed acceptance recipe arms it.</summary>
public static class NetConditionsFixture
{
	private static readonly object Sync = new();
	private static readonly Random Roll = new();
	private static readonly List<(ulong Peer, byte[] Data, long Due)> Pending = [];
	private static readonly Dictionary<ulong, long> LastDue = [];
	private static IpDirectTransport? _target;
	private static NetConditionsProfile _profile;
	private static bool _installed;
	[ThreadStatic]
	private static bool _delivering;

	/// <summary>Sets or reads the fixture's local profile. This never changes player configuration.</summary>
	public static NetConditionsProfile Apply(IpDirectTransport transport, string mode, NetConditionsProfile profile)
	{
		lock (Sync)
		{
			if (!ReferenceEquals(_target, transport) && _target is not null)
			{
				throw new InvalidOperationException("The acceptance fixture is already attached to another transport.");
			}

			if (mode == "set")
			{
				Install();
				_target = transport;
				_profile = profile.Clamp();
			}
			else if (mode == "clear")
			{
				Clear();
			}
			else if (mode != "read")
			{
				throw new ArgumentException("Expected set, clear, or read.", nameof(mode));
			}

			return _profile;
		}
	}

	private static void Install()
	{
		if (_installed)
		{
			return;
		}

		var harmony = new Harmony("CasualtiesUnknownOnline.Acceptance.NetConditions");
		var fixture = typeof(NetConditionsFixture);
		var transport = typeof(IpDirectTransport);
		harmony.Patch(AccessTools.Method(transport, nameof(IpDirectTransport.SendTo)),
			prefix: new HarmonyMethod(fixture, nameof(BeforeSend)));
		harmony.Patch(AccessTools.Method(transport, nameof(IpDirectTransport.Disconnect)),
			prefix: new HarmonyMethod(fixture, nameof(BeforeDisconnect)));
		_installed = true;
	}

	private static bool BeforeSend(IpDirectTransport __instance, ulong peerId, byte[] data, bool reliable, ref bool __result)
	{
		lock (Sync)
		{
			if (_delivering || !ReferenceEquals(_target, __instance) || !_profile.Enabled || !__instance.IsConnected(peerId))
			{
				return true;
			}

			if (!_profile.Drops(reliable, Roll.NextDouble()))
			{
				var delay = _profile.DelayMs(Roll.NextDouble());
				if (delay == 0 && !LastDue.ContainsKey(peerId))
				{
					return true;
				}

				var due = Stopwatch.GetTimestamp() + delay * Stopwatch.Frequency / 1000;
				if (LastDue.TryGetValue(peerId, out var last))
				{
					due = Math.Max(due, last);
				}

				LastDue[peerId] = due;
				Pending.Add((peerId, (byte[])data.Clone(), due));
			}

			__result = true;
			return false;
		}
	}

	private static void BeforeDisconnect(IpDirectTransport __instance)
	{
		lock (Sync)
		{
			if (ReferenceEquals(_target, __instance))
			{
				Clear();
			}
		}
	}

	internal static void Pump()
	{
		lock (Sync)
		{
			if (_target is not { } transport || Pending.Count == 0)
			{
				return;
			}

			var now = Stopwatch.GetTimestamp();
			try
			{
				_delivering = true;
				for (var i = 0; i < Pending.Count;)
				{
					var (peer, data, due) = Pending[i];
					if (due > now)
					{
						i++;
						continue;
					}

					Pending.RemoveAt(i);
					if (LastDue.TryGetValue(peer, out var last) && due >= last)
					{
						LastDue.Remove(peer);
					}

					transport.SendTo(peer, data, reliable: true);
				}
			}
			finally
			{
				_delivering = false;
			}
		}
	}

	private static void Clear()
	{
		_target = null;
		_profile = NetConditionsProfile.Off;
		Pending.Clear();
		LastDue.Clear();
	}
}
