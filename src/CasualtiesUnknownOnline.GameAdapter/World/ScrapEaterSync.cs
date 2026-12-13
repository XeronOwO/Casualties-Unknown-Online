using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Both players select scrap natively; only a paid kernel transition can turn the gauge or unlock doors.</summary>
internal sealed class ScrapEaterSync(IWorldControl world, ISessionControl session, TrapStateRegistry state,
	ItemKernelAuthority authority, CarriedInventoryReporter inventory, CloneFactTable clones, ItemApplication items, ILogger<ScrapEaterSync> log)
{
	private readonly MechanismPaymentProjection _payment = new(ScrapPayment.Kind, ScrapPayment.Material, session, clones, items);
	private readonly Dictionary<EntityPosition, float> _pending = [];
	private WorldReportGeneration? _pendingGeneration;
	internal bool WaitingForWorld { get; private set; }
	private WorldReportGeneration? Generation => world.CurrentGeneration is { } generation ? new(generation.RunEpoch, generation.LayerIndex) : null;
	private bool Ready => session.LocalInWorld && HarmonyTraverse.HasLiveWorld && WorldGeneration.world.worldExists && !HarmonyTraverse.IsRegenerating();

	internal void Bind()
	{
		authority.BatchCommitted += OnCommitted;
		authority.BatchApplied += OnCommitted;
		authority.CheckpointRestored += _payment.OnCheckpointRestored;
	}

	internal void Unbind()
	{
		authority.BatchCommitted -= OnCommitted;
		authority.BatchApplied -= OnCommitted;
		authority.CheckpointRestored -= _payment.OnCheckpointRestored;
		Reset();
	}

	internal void Reset()
	{
		_pending.Clear();
		_pendingGeneration = null;
		WaitingForWorld = false;
	}

	internal bool HandleUse(ScrapEaterScript eater)
	{
		if (!session.SessionActive)
		{
			return false;
		}

		if (!Ready || Generation is not { } generation || eater.scrapAmount >= ScrapEaterScript.target
			|| PlayerCamera.main?.body is not { } body || !body.FindByIdThorough(ScrapPayment.Material, out var scrap)
			|| !(scrap.condition > 0f) || AddressOf(eater) is not { } address)
		{
			return true;
		}

		var itemId = inventory.EnsureRegistered(scrap, authority);
		if (itemId != 0)
		{
			if (session.Role == SessionRole.Host)
			{
				Commit(session.LocalSteamId, address, itemId);
			}
			else
			{
				world.SendEntityEvent(ScrapPayment.Request(address, itemId, generation));
			}
		}

		return true;
	}

	internal void Receive(ulong sender, EntityEventMsg request)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive || sender == session.LocalSteamId
			|| !session.TryGetMember(sender, out var member) || !member.Handshaken || !member.InWorld || !Ready
			|| ScrapPayment.ReadRequest(request, Generation) is not { } address)
		{
			log.LogDebug("[ScrapEater] refused invalid or stale payment intent from {Sender}.", sender);
			return;
		}

		Commit(sender, address, request.ScrapItemId);
	}

	private void Commit(ulong payer, EntityPosition address, ulong itemId)
	{
		var eater = Find(address, out var uniqueCell);
		if (eater == null || eater.scrapAmount >= ScrapEaterScript.target // Unity object — ==
			|| !state.TryFeedScrap(payer, address, itemId, ScrapEaterScript.target, uniqueCell))
		{
			log.LogDebug("[ScrapEater] refused {Item} at {Address} for {Payer}.", itemId, address, payer);
		}
	}

	private void OnCommitted(CommittedBatch batch)
	{
		if (_payment.Apply(batch) is { } fact)
		{
			Project(fact.Position, fact.PaidAmount, live: true);
		}
	}

	internal bool Restore(EntityEventMsg row)
	{
		if (ScrapPayment.ReadAddress(row, allowLegacyCell: true) is not { } address)
		{
			return false;
		}

		var amount = ScrapPayment.IsExact(address) ? row.ScrapAmount : row.Extra / 100f * ScrapEaterScript.target;
		return Project(address, amount, live: false);
	}

	private bool Project(EntityPosition address, float amount, bool live)
	{
		RefreshPending();
		if (_pending.TryGetValue(address, out var previous))
		{
			amount = Mathf.Max(previous, amount);
		}
		var waiting = live && !Ready;
		var eater = waiting ? null : Find(address, out _);
		if (eater != null) // Unity object — ==
		{
			_pending.Remove(address);
			// A held entry checkpoint can predate the latest live batch on this machine.
			if (amount >= eater.scrapAmount)
			{
				TrapStateActions.ApplyScrapEater(eater, amount, live);
			}
			return true;
		}

		if (session.Role == SessionRole.Guest && _pendingGeneration is not null && ScrapPayment.IsExact(address))
		{
			_pending[address] = amount;
			WaitingForWorld |= waiting;
		}
		return false;
	}

	internal void OnWorldReady()
	{
		RefreshPending();
		WaitingForWorld = false;
		foreach (var row in new List<KeyValuePair<EntityPosition, float>>(_pending))
		{
			Project(row.Key, row.Value, live: false);
		}
	}

	internal void OnStarted(ScrapEaterScript eater)
	{
		// Capture the original mount before physics can move it. A runtime creation may arrive after the checkpoint.
		if (AddressOf(eater) is not { } address || _pending.Count == 0 || WaitingForWorld)
		{
			return;
		}

		RefreshPending();
		if (_pending.TryGetValue(address, out var amount))
		{
			Project(address, amount, live: false);
		}
	}

	private void RefreshPending()
	{
		if (_pendingGeneration != Generation)
		{
			_pending.Clear();
			_pendingGeneration = Generation;
			WaitingForWorld = false;
		}
	}

	private static EntityPosition? AddressOf(ScrapEaterScript eater)
	{
		if (!eater.TryGetComponent<BuildingEntity>(out var building))
		{
			return null;
		}
		if (RuntimeEntityCreation.TryRead(building, out var key))
		{
			return new EntityPosition(key.X, key.Y) { PrefabId = key.Id, CreatorId = key.CreatorSteamId, CreationSequence = key.CreationSequence };
		}

		var mount = GeneratedBuildingMount.PositionOf(building);
		return EntityPosition.FromPlacement(mount.x, mount.y);
	}

	private static ScrapEaterScript? Find(EntityPosition address, out bool uniqueCell)
	{
		ScrapEaterScript? match = null;
		var count = 0;
		var legacy = address.Placement is null && address.CreationSequence == 0;
		foreach (var eater in Object.FindObjectsOfType<ScrapEaterScript>(true))
		{
			if (AddressOf(eater) is not { } candidate || candidate.X != address.X || candidate.Y != address.Y)
			{
				continue;
			}
			if (candidate.Placement is not null)
			{
				count++;
			}
			if (candidate != address && !(legacy && candidate.Placement is not null))
			{
				continue;
			}
			if (match != null) // Unity object — ==
			{
				uniqueCell = false;
				return null;
			}
			match = eater;
		}
		uniqueCell = count == 1;
		return match;
	}
}
