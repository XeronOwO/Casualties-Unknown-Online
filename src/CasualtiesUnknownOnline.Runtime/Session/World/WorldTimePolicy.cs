using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// Pure world-time policy (no Unity, no clock): the host feeds per-player state
/// and the current request, this returns the authoritative speed. Priority:
/// automatic acceleration under the room rule (its speed, request cleared) > the
/// requested speed > Normal.
/// The game's own black-screen acceleration triggers below 20 consciousness
/// (PlayerCamera.HandleUnconsciousScreen) and picks 3.5× while brain-dying, otherwise 25× —
/// the session uses the same thresholds and the slowest fair speed (any dying
/// player ⇒ 3.5×).
/// A manual Fast/SuperFast request is HONORED while the group is awake: the
/// initiator applies it locally at once and the host accepts first (user ruling
/// 2026-09-18, `done/world-time-local-initiation.md`) after checking the host's
/// live permission. Automatic sleep and native transitions are separate.
/// </summary>
public static class WorldTimePolicy
{
	/// <summary>Below this consciousness the game's black-screen fast-forward can start (PlayerCamera.HandleUnconsciousScreen).</summary>
	public const float SleepConsciousnessThreshold = 20f;

	public static bool AllowsManualChange(ManualWorldSpeedAccess permission, bool isHost) =>
		permission == ManualWorldSpeedAccess.Anyone || (permission == ManualWorldSpeedAccess.HostOnly && isHost);

	public static bool AllowsRequest(WorldTimeRequestKind kind, ManualWorldSpeedAccess permission, bool isHost) => kind switch
	{
		WorldTimeRequestKind.Manual => AllowsManualChange(permission, isHost),
		WorldTimeRequestKind.ScriptedReset => true,
		_ => false,
	};

	/// <summary>Retire only a revoked manual acceleration. A scripted clock write has no manual initiator.</summary>
	public static WorldTimeSpeed RetainRequest(WorldTimeSpeed speed, bool? initiatedByHost, ManualWorldSpeedAccess permission) =>
		initiatedByHost is bool host && !AllowsManualChange(permission, host) ? WorldTimeSpeed.Normal : speed;

	/// <summary>Guests may only request the three manual speeds — sleep speeds are host-computed, Slowmo/Paused are local-only.</summary>
	public static bool IsGuestRequestSpeed(WorldTimeSpeed speed) =>
		speed is WorldTimeSpeed.Normal or WorldTimeSpeed.Fast or WorldTimeSpeed.SuperFast;

	/// <summary>The five speeds CUO synchronizes; anything else a peer names is not a world-time speed.</summary>
	public static bool IsSynchronizedSpeed(WorldTimeSpeed speed) =>
		speed is WorldTimeSpeed.Normal or WorldTimeSpeed.Fast or WorldTimeSpeed.SuperFast
			or WorldTimeSpeed.UnconsciousFast or WorldTimeSpeed.DyingFast;

	/// <summary>An unknown value is not a world-time speed, so Normal is the only safe stand-in (used on both the request and the receive path).</summary>
	public static WorldTimeSpeed NormalizeSpeed(WorldTimeSpeed speed) =>
		IsSynchronizedSpeed(speed) ? speed : WorldTimeSpeed.Normal;

	/// <summary>
	/// All living players must have crossed the native blackout threshold.
	/// Sleep-only also requires the actual sleep flag, including during wake-up.
	/// A missing body snapshot holds the clock at normal speed.
	/// </summary>
	public static WorldTimeSpeed DecideSleepSpeed(IReadOnlyList<WorldTimePlayerState> players,
		SleepAccelerationMode mode = SleepAccelerationMode.Unconscious)
	{
		if (mode is not (SleepAccelerationMode.Unconscious or SleepAccelerationMode.Sleeping))
		{
			return WorldTimeSpeed.Normal;
		}

		var anyAlive = false;
		var anyDying = false;
		foreach (var player in players)
		{
			if (!player.StateKnown)
			{
				return WorldTimeSpeed.Normal; // never accelerate over an unobserved player
			}

			if (!player.Alive)
			{
				continue;
			}

			anyAlive = true;
			if (!(player.Consciousness < SleepConsciousnessThreshold)
				|| (mode == SleepAccelerationMode.Sleeping && !player.Sleeping))
			{
				return WorldTimeSpeed.Normal;
			}

			if (player.BrainDying)
			{
				anyDying = true;
			}
		}

		if (!anyAlive)
		{
			return WorldTimeSpeed.Normal;
		}

		return anyDying ? WorldTimeSpeed.DyingFast : WorldTimeSpeed.UnconsciousFast;
	}

	/// <summary>
	/// Decides the session speed and the request value to keep. The
	/// configured sleep branch owns the clock while it applies (its speed,
	/// request cleared); otherwise the request stands — a manual acceleration is
	/// no longer discarded for an awake group, and an unrepresentable value
	/// degrades to Normal instead of reaching the wire.
	/// </summary>
	public static WorldTimeDecision Decide(WorldTimeSpeed requested, IReadOnlyList<WorldTimePlayerState> players,
		SleepAccelerationMode mode = SleepAccelerationMode.Unconscious)
	{
		var sleepSpeed = DecideSleepSpeed(players, mode);
		if (sleepSpeed != WorldTimeSpeed.Normal)
		{
			return new WorldTimeDecision(sleepSpeed, WorldTimeSpeed.Normal);
		}

		var standing = NormalizeSpeed(requested);
		return new WorldTimeDecision(standing, standing);
	}
}
