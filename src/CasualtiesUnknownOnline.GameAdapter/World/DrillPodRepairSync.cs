using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>One committed repair and one exact payment, projected onto the native pod and payer.</summary>
internal sealed class DrillPodRepairSync(IWorldControl world, ISessionControl session, TrapStateRegistry state,
	ItemKernelAuthority authority, ItemIdAllocator ids, CloneFactTable clones, ItemApplication items, ILogger<DrillPodRepairSync> log)
{
	private const string PodId = "drillpod";
	private const string KitId = "drillrepairkit";
	private static readonly AccessTools.FieldRef<DrillPod, bool> Working = AccessTools.FieldRefAccess<DrillPod, bool>("working");
	private readonly HashSet<EntityPosition> _pending = [];
	private WorldReportGeneration? _pendingGeneration;
	private WorldReportGeneration? Generation => world.CurrentGeneration is { } generation ? new(generation.RunEpoch, generation.LayerIndex) : null;
	private static bool CanCommit => HarmonyTraverse.HasLiveWorld && WorldGeneration.world.worldExists && !HarmonyTraverse.IsRegenerating();

	internal void Bind()
	{
		authority.BatchCommitted += OnCommitted;
		authority.BatchApplied += OnCommitted;
		authority.CheckpointRestored += OnCheckpointRestored;
	}

	internal void Unbind()
	{
		authority.BatchCommitted -= OnCommitted;
		authority.BatchApplied -= OnCommitted;
		authority.CheckpointRestored -= OnCheckpointRestored;
		Reset();
	}

	internal void Reset()
	{
		_pending.Clear();
		_pendingGeneration = null;
	}

	internal bool HandleUse(DrillPod pod)
	{
		if (!session.SessionActive)
		{
			return false;
		}

		if (!session.LocalInWorld || !CanCommit || Working(pod) || Generation is not { } generation
			|| PlayerCamera.main?.body is not { } body || !body.FindByIdThorough(KitId, out var kit)
			|| pod.GetComponent<BuildingEntity>() is not { } building || BuildingEntityLookup.StableAddress(building) is not { } address)
		{
			return true;
		}

		var kitId = ids.EnsureId(kit);
		if (kitId != 0)
		{
			if (session.Role == SessionRole.Host)
			{
				Commit(session.LocalSteamId, address, kitId);
			}
			else
			{
				world.SendEntityEvent(new EntityEventMsg
				{
					Kind = EntityEventKind.DrillPodRepaired,
					Generation = WorldReportGeneration.Stamp(generation),
					RepairKitId = kitId,
					CreationKey = address.CreationSequence == 0 ? null : new RuntimeEntityKeyMsg
					{
						Id = PodId,
						CellX = address.X,
						CellY = address.Y,
						CreatorSteamId = address.CreatorId,
						CreationSequence = address.CreationSequence,
					},
					Position = address.Placement is { } placement ? new NetVector2Msg(placement.X, placement.Y) : new NetVector2Msg(),
					ExactPlacement = address.Placement is not null,
				});
			}
		}

		return true;
	}

	internal void Receive(ulong sender, EntityEventMsg request)
	{
		if (session.Role != SessionRole.Host)
		{
			return;
		}

		if (!session.TryGetMember(sender, out var peer) || !peer.Handshaken || !peer.InWorld)
		{
			log.LogDebug("[PodRepair] intent refused: sender is not an in-world member.");
			return;
		}

		if (!session.LocalInWorld || !CanCommit || WorldReportGeneration.Relate(Generation, request.Generation) != WorldGenerationRelation.Current)
		{
			log.LogDebug("[PodRepair] intent refused: host has no matching ready generation.");
			return;
		}

		if (request.RepairKitId == 0 || request.Drops.Count != 0 || request.Extra != 0 || ReadAddress(request) is not { } address)
		{
			log.LogDebug("[PodRepair] intent refused: invalid pod/payment shape.");
			return;
		}

		Commit(sender, address, request.RepairKitId);
	}

	private void Commit(ulong payer, EntityPosition address, ulong kitId)
	{
		if (Find(address) is not { } pod || Working(pod))
		{
			log.LogDebug("[PodRepair] intent refused: exact pod missing, ambiguous or already working.");
			return;
		}

		if (!state.TryRepairDrillPod(payer, address, kitId))
		{
			log.LogDebug("[PodRepair] intent refused: no atomic pod and kit commit.");
		}
	}

	private void OnCommitted(CommittedBatch batch)
	{
		TrapStateChangedEvent? repair = null;
		ItemDestroyedEvent? payment = null;
		foreach (var fact in batch.Events)
		{
			if (fact is TrapStateChangedEvent { Kind: (int)EntityEventKind.DrillPodRepaired } repaired)
			{
				repair = repaired;
			}
			else if (fact is ItemDestroyedEvent { Kind: TerminalKind.Consumed, Identity.DefinitionId: KitId } consumed)
			{
				payment = consumed;
			}
		}

		if (repair is null || payment is null)
		{
			return;
		}

		var payer = batch.Actor.Value;
		var paidId = payment.Identity.InstanceId;
		clones.RetireCarriedItem(payer, paidId);
		RetirePayment(paidId);
		Project(repair.Position, playSound: true);
	}

	private void OnCheckpointRestored(GameCheckpoint checkpoint)
	{
		if (session.Role != SessionRole.Guest)
		{
			return;
		}

		// A following guest can keep its body during generation, so payment does not
		// depend on native pod readiness. A fresh body uses the filtered handback.

		foreach (var row in checkpoint.Items)
		{
			if (row.Identity.DefinitionId == KitId && row.Location.Kind == ItemLocationKind.Terminal)
			{
				clones.RemoveCarriedItem(row.Identity.InstanceId);
				RetirePayment(row.Identity.InstanceId);
			}
		}
	}

	private void RetirePayment(ulong paidId)
	{
		var camera = PlayerCamera.main;
		if (camera != null && camera.body != null) // Unity objects can outlive the native instance.
		{
			PlayerInventoryPlacement.RemoveCarriedItemFromLocalBody(camera.body, paidId);
		}

		// The payer can move or drop the object while the host's reply is in flight.
		// Retire its local world/standing incarnation by the same exact id, if present.
		items.RetireCommittedWorldCopy(paidId);
	}

	internal bool Restore(EntityEventMsg fact) => ReadAddress(fact) is { } address && Project(address, playSound: false);

	private bool Project(EntityPosition address, bool playSound)
	{
		if (Find(address) is { } pod)
		{
			Apply(pod, playSound);
			return true;
		}

		if (session.Role == SessionRole.Guest && Generation is { } generation)
		{
			RefreshPending(generation);
			_pending.Add(address);
		}

		return false;
	}

	internal void OnBuildingStarted(BuildingEntity building)
	{
		if (building.id != PodId || _pending.Count == 0)
		{
			return;
		}

		RefreshPending(Generation);
		if (BuildingEntityLookup.StableAddress(building) is { } address && _pending.Contains(address) && Find(address) is { } pod)
		{
			_pending.Remove(address);
			Apply(pod, playSound: false);
		}
	}

	private void RefreshPending(WorldReportGeneration? generation)
	{
		if (_pendingGeneration != generation)
		{
			_pending.Clear();
			_pendingGeneration = generation;
		}
	}

	private static DrillPod? Find(EntityPosition address)
	{
		var building = BuildingEntityLookup.ByAddress(address);
		return building != null ? building.GetComponent<DrillPod>() : null;
	}

	private static EntityPosition? ReadAddress(EntityEventMsg msg)
	{
		if (msg.CreationKey is { } key)
		{
			return !msg.ExactPlacement && key.Id == PodId && key.CreatorSteamId != 0 && key.CreationSequence != 0
				? new EntityPosition(key.CellX, key.CellY) { PrefabId = PodId, CreatorId = key.CreatorSteamId, CreationSequence = key.CreationSequence }
				: null;
		}

		return msg.ExactPlacement && msg.Position is { } pos && Finite(pos.X) && Finite(pos.Y)
			? EntityPosition.FromPlacement(pos.X, pos.Y) with { PrefabId = PodId }
			: null;
	}

	private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

	private static void Apply(DrillPod pod, bool playSound)
	{
		var first = !Working(pod);
		Working(pod) = true;
		Object.Destroy(pod.GetComponent<UsableObject>());
		var building = pod.GetComponent<BuildingEntity>();
		building.skipDescriptionSet = true;
		building.description = Locale.GetBuilding("drillpoddscfixed");
		if (first && playSound)
		{
			Sound.Play("drillpodrepair", pod.transform.position, false, false, null, 1f, 1f, false, false);
		}
	}
}
