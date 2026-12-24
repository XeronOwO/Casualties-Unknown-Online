using System;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>
/// The local sender's ceiling for continuous state streams, read live for each outgoing peer.
/// Periodic full snapshots, discrete events, terminal actions and native simulation have their own clocks.
/// </summary>
public sealed class StateStreamOptions
{
	public const int DefaultStateStreamHz = 20;
	public const int MinStateStreamHz = 1;
	public const int MaxStateStreamHz = 60;

	private int _stateStreamHz = DefaultStateStreamHz;

	/// <summary>Snapshots per second (clamped to 1-60).</summary>
	public int StateStreamHz
	{
		get => _stateStreamHz;
		set => _stateStreamHz = Math.Max(MinStateStreamHz, Math.Min(MaxStateStreamHz, value));
	}

	/// <summary>The send throttle interval in seconds for the configured cadence.</summary>
	public float SendIntervalSeconds => 1f / _stateStreamHz;
}
