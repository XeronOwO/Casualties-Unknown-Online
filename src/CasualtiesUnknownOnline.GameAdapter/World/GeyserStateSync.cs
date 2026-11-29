using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// The geysers' liquid types as a creation-time initial condition (#128).
/// GeyserScript.Start rolls the type from the PUBLIC random stream
/// (GeyserScript.cs:12) — NOT the isolated generation stream (Start runs in
/// the wrapped coroutine's yield gaps, WorldGenRandomIsolation seals the
/// generator's OWN consumption only) — so every side's copy can roll a
/// different type. The host's roll is the authority for GENERATION-time
/// geysers. The host broadcasts the decided types on generation completion.
/// World entry and periodic repair send current types after the trap layout
/// so guests can materialize missing spouts first. Runtime-created geysers carry
/// their type IN the creation message instead (EntitySpawnedMsg.LiquidType,
/// EntitySpawnSync — one message per operation); the periodic re-send here
/// is the fallback for a lost report. The GeyserActivated event carries no
/// liquidType: the spout's type is an initial condition, not an event
/// payload.
/// </summary>
internal sealed class GeyserStateSync(IWorldControl world, ISessionControl session, ILogger<GeyserStateSync> log)
{
	private readonly IWorldControl _world = world;
	private readonly ISessionControl _session = session;
	private readonly ILogger<GeyserStateSync> _log = log;

	/// <summary>Set once the current generation completed — the first host-frame broadcasts the full set.</summary>
	private bool _sentOnce;
	private (WorldReportGeneration Generation, IReadOnlyList<GeyserStateEntryMsg> Entries)? _pending;

	internal void BindToSession() => _world.GeyserStateReceived += OnGeyserStateReceived;

	internal void Unbind()
	{
		_world.GeyserStateReceived -= OnGeyserStateReceived;
		Reset();
	}

	internal void Reset()
	{
		_sentOnce = false;
		_pending = null;
	}

	internal void Update(bool enteringWorld)
	{
		if (_session.Role == SessionRole.Guest)
		{
			if (_pending is { } pending && !enteringWorld && HarmonyTraverse.HasLiveWorld)
			{
				_pending = null;
				if (WorldReportGeneration.Relate(pending.Generation, _world.CurrentGeneration) == WorldGenerationRelation.Current)
				{
					var applied = GeyserStateTable.Apply(pending.Entries, _log);
					_log.LogInformation("[GeyserSnapshot] applied {Applied} host liquid type(s).", applied);
				}
			}
			return;
		}

		var world = WorldGeneration.world;
		if (world == null || HarmonyTraverse.IsGenerating()) // Unity object — ==; a new world/layer is generating — the old layer's geysers are gone
		{
			_sentOnce = false;
			return;
		}

		if (!_sentOnce && _session.Role == SessionRole.Host && _session.SessionActive)
		{
			_sentOnce = true;
			_world.SendGeyserStateSnapshot(GeyserStateTable.Capture());
		}
	}

	/// <summary>Guest side: the host's authoritative liquid types arrived — write
	/// each onto the local GeyserScript (position-keyed: deterministic world
	/// entities sit at the same place on both sides; the &lt;3 m radius tolerates
	/// the rumble jitter). The frame pump applies it after the trap layout
	/// has had a chance to create the matching world objects.</summary>
	internal void OnGeyserStateReceived(IReadOnlyList<GeyserStateEntryMsg> geysers)
	{
		if (_world.CurrentGeneration is { } stamp)
		{
			_pending = (new(stamp.RunEpoch, stamp.LayerIndex), geysers);
		}
	}

	/// <summary>
	/// The geyser's own <c>Start</c> rolls its liquid type from the PUBLIC random
	/// stream after a restore may already have written the saved type (an inactive
	/// geyser often runs Start only on activation). The adapter's write is the
	/// authority; re-apply the remembered type as soon as the roll lands.
	/// </summary>
	[HarmonyPatch(typeof(GeyserScript), "Start")]
	private static class GeyserStartPatch
	{
		private static void Postfix(GeyserScript __instance)
		{
			GeyserStateTable.MarkStarted(__instance);
			GeyserStateTable.ReapplyRestoredType(__instance);
		}
	}
}
