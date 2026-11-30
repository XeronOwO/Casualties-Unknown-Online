using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Commits blade loss and native scrap together on the host.</summary>
internal sealed class FanBladeSync(IWorldControl world, ISessionControl session, ItemIdAllocator itemIds, ILogger<FanBladeSync> log)
{
	private const byte BothBlades = 3;
	private const string FanId = "fan";
	private static readonly AccessTools.FieldRef<FanTrap, float> SpeedMultiplier = AccessTools.FieldRefAccess<FanTrap, float>("speedMult");
	private readonly Dictionary<EntityPosition, byte> _pending = [];
	private WorldReportGeneration? _pendingGeneration;
	private WorldReportGeneration? CurrentGeneration => world.CurrentGeneration is { } generation
		? new(generation.RunEpoch, generation.LayerIndex)
		: null;

	internal void OnStarted(FanTrap fan)
	{
		RefreshPending();
		var address = AddressOf(fan);
		if (_pending.TryGetValue(address, out var mask))
		{
			_pending.Remove(address);
			ApplyMask(fan, mask, liveEvent: false);
		}
	}

	internal bool HandleBreak(FanTrap fan, int bladeIndex)
	{
		if (!session.SessionActive)
		{
			return false;
		}

		if (!session.LocalInWorld || bladeIndex is < 0 or > 1 || !Blade(fan, bladeIndex).gameObject.activeSelf
			|| CurrentGeneration is not { } generation)
		{
			return true;
		}

		var address = AddressOf(fan);
		if (session.Role == SessionRole.Host)
		{
			Commit(fan, address, bladeIndex, generation);
		}
		else
		{
			// The body owner already judged and applied its wound. The host decides the shared break.
			world.SendEntityEvent(CreateMessage(address, (byte)(1 << bladeIndex), generation));
		}

		return true;
	}

	internal void Receive(ulong sender, EntityEventMsg message)
	{
		var current = CurrentGeneration;
		if (!session.SessionActive || WorldReportGeneration.Relate(current, message.Generation) != WorldGenerationRelation.Current
			|| !TryDecodeAddress(message, out var address))
		{
			return;
		}

		if (session.Role != SessionRole.Host)
		{
			if (sender == session.HostSteamId)
			{
				Replay(message, liveEvent: true);
			}
			return;
		}

		if (sender == session.LocalSteamId || !session.IsRemoteInWorld(sender) || message.Drops.Count != 0
			|| message.Extra is < 1 or > 2 || current is not { } generation)
		{
			return;
		}

		var fan = Find(address);
		if (fan != null) // Unity object — ==
		{
			Commit(fan, AddressOf(fan), message.Extra - 1, generation);
		}
	}

	internal bool Replay(EntityEventMsg message, bool liveEvent)
	{
		if (message.Extra is < 1 or > BothBlades || !TryDecodeAddress(message, out var address))
		{
			return false;
		}

		var fan = Find(address);
		if (fan != null) // Unity object — ==
		{
			ApplyMask(fan, message.Extra, liveEvent);
			return true;
		}

		if (session.Role != SessionRole.Guest || CurrentGeneration is null)
		{
			return false;
		}

		// A checkpoint and its runtime creations may arrive on different channels.
		RefreshPending();
		_pending.TryGetValue(address, out var pending);
		_pending[address] = (byte)(pending | message.Extra);
		return true;
	}

	internal void Reset()
	{
		_pending.Clear();
		_pendingGeneration = null;
	}

	private void RefreshPending()
	{
		var current = CurrentGeneration;
		if (current != _pendingGeneration)
		{
			_pending.Clear();
			_pendingGeneration = current;
		}
	}

	private void Commit(FanTrap fan, EntityPosition address, int bladeIndex, WorldReportGeneration generation)
	{
		var blade = Blade(fan, bladeIndex);
		if (!blade.gameObject.activeSelf)
		{
			return;
		}

		// FanTrap.BreakFan's native scrap creation and initial condition/motion.
		var scrap = Utils.Create("scrapmetal", blade.transform.position, Random.value * 360f).GetComponent<Item>();
		scrap.condition = Random.value * 0.2f;
		scrap.rb.velocity = new Vector2(Random.Range(-4f, 4f), Random.value * 10f);
		var itemId = itemIds.EnsureId(scrap);
		var mask = (byte)(BrokenMask(fan) | (1 << bladeIndex));
		var message = CreateMessage(address, mask, generation);
		var position = scrap.transform.position;
		var velocity = scrap.rb.velocity;
		message.Drops.Add(new TrapDropEntryMsg
		{
			ItemId = itemId,
			Item = ItemStateCodec.CaptureItem(scrap, -1),
			Position = new NetVector2Msg(position.x, position.y),
			Velocity = new NetVector2Msg(velocity.x, velocity.y),
			Rotation = scrap.transform.eulerAngles.z,
			AngularVelocity = scrap.rb.angularVelocity,
		});

		if (itemId == 0 || !world.SendEntityEvent(message))
		{
			// Item.Start has not run. Clear its id before the rejected preparation can report a death.
			ItemInstanceId.ZeroSubtree(scrap);
			scrap.gameObject.SetActive(false);
			Object.Destroy(scrap.gameObject);
			log.LogWarning("[FanBlade] could not commit blade {Blade} at {Address}.", bladeIndex, address);
			return;
		}

		ApplyMask(fan, mask, liveEvent: true);
		log.LogInformation("[FanBlade] committed mask {Mask} at {Address} with scrap {ItemId}.", mask, address, itemId);
	}

	private static SpriteRenderer Blade(FanTrap fan, int index) => index == 0 ? fan.fan1 : fan.fan2;

	private static int BrokenMask(FanTrap fan) =>
		(fan.fan1.gameObject.activeSelf ? 0 : 1) | (fan.fan2.gameObject.activeSelf ? 0 : 2);

	private static void ApplyMask(FanTrap fan, byte mask, bool liveEvent)
	{
		for (var index = 0; index < 2; index++)
		{
			var blade = Blade(fan, index);
			if ((mask & (1 << index)) == 0 || !blade.gameObject.activeSelf)
			{
				continue;
			}

			if (liveEvent)
			{
				BuildingEntity.CreateBreakParticle(blade);
				Sound.Play("fansnap", fan.transform.position, false, true, null, 1f, 1f, false, false);
			}

			blade.gameObject.SetActive(false);
			SpeedMultiplier(fan) -= 0.5f;
		}

		if (SpeedMultiplier(fan) <= 0f && fan.TryGetComponent<BuildingEntity>(out var building))
		{
			building.description = Locale.GetBuilding("fandsc2");
		}
	}

	private FanTrap? Find(EntityPosition address)
	{
		FanTrap? found = null;
		foreach (var fan in Object.FindObjectsOfType<FanTrap>(true))
		{
			var candidate = AddressOf(fan);
			if (address.Placement is null)
			{
				// Earlier saves addressed stock fans by cell. Replay a legacy fact
				// only when its cell resolves to a single fan.
				candidate = candidate with { Placement = null };
			}

			if (candidate != address)
			{
				continue;
			}

			if (found != null) // Unity object — ==
			{
				log.LogWarning("[FanBlade] placement {Address} identifies more than one fan.", address);
				return null;
			}

			found = fan;
		}
		return found;
	}

	private static EntityPosition AddressOf(FanTrap fan)
	{
		if (RuntimeEntityCreation.TryReadOnEntityOf(fan, out var key) && key.CreationSequence != 0)
		{
			return new EntityPosition(key.X, key.Y) { CreatorId = key.CreatorSteamId, CreationSequence = key.CreationSequence };
		}

		var placement = GeneratedBuildingMount.PositionOf(fan.GetComponent<BuildingEntity>());
		return EntityPosition.FromPlacement(placement.x, placement.y);
	}

	private static EntityEventMsg CreateMessage(EntityPosition address, byte mask, WorldReportGeneration generation) => new()
	{
		Kind = EntityEventKind.FanBladesChanged,
		Position = address.Placement is { } placement
			? new NetVector2Msg(placement.X, placement.Y)
			: new NetVector2Msg(address.CenterX, address.CenterY),
		ExactPlacement = address.Placement is not null,
		Extra = mask,
		CreationKey = address.CreationSequence == 0 ? null
			: new RuntimeEntityKey(FanId, address.X, address.Y, address.CreatorId, address.CreationSequence).ToKeyMsg(),
		Generation = WorldReportGeneration.Stamp(generation),
	};

	private static bool TryDecodeAddress(EntityEventMsg message, out EntityPosition address)
	{
		var x = message.Position.X;
		var y = message.Position.Y;
		if (float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y))
		{
			address = default;
			return false;
		}

		address = message.ExactPlacement ? EntityPosition.FromPlacement(x, y) : EntityPosition.FromWorld(x, y);
		if (message.CreationKey is not { } key)
		{
			return true;
		}

		if (message.ExactPlacement || key.Id != FanId || key.CreationSequence == 0 || key.CellX != address.X || key.CellY != address.Y)
		{
			return false;
		}

		address = address with { CreatorId = key.CreatorSteamId, CreationSequence = key.CreationSequence };
		return true;
	}
}
