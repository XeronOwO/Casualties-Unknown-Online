using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Live effects of spending a core or gravity bag and triggering the native keypad trap.</summary>
internal sealed class HazardPulseSync(IWorldControl world, ISessionControl session, IEntitySyncControl entities,
	RemoteVitalsService vitals, ItemKernelAuthority kernel, CarriedInventoryReporter carried)
{
	private const int Radius = 8;
	private readonly HashSet<ulong> _spent = [];
	private readonly Dictionary<ulong, RemoteVitalsSnapshot> _cooled = [];
	private (ulong Run, int Layer)? _generation;

	internal void BindToSession() => world.Hazards.HazardPulseReceived += Receive;

	internal void Unbind()
	{
		world.Hazards.HazardPulseReceived -= Receive;
		_spent.Clear();
		_cooled.Clear();
		_generation = null;
	}

	private bool Ready => session.LocalInWorld && HarmonyTraverse.HasLiveWorld && !HarmonyTraverse.IsRegenerating()
		&& PlayerCamera.main != null && PlayerCamera.main.body != null && FluidManager.main != null;

	internal bool Update(Item item, CustomItemBehaviour behavior)
	{
		if (!Ready || item.condition <= 0f || ItemWorldSync.IsDisplayProxy(item) || StandingItems.Is(item)
			|| (ItemWorldSync.IsWorldItem(item) && session.Role != SessionRole.Host))
		{
			return false;
		}

		// The native Update checks only its own camera. Also evaluate nearby bodies
		// from the same remote samples that drive their pose and visible temperature.
		var players = entities.RemotePlayers;
		var center = (Vector2)item.transform.position;
		for (var i = 0; i < players.Count; i++)
		{
			var player = players[i];
			if (player.Alive && player.StateReceivedMs >= 0 && session.IsRemoteInWorld(player.SteamId)
				&& (new Vector2(player.Position.X, player.Position.Y) - center).sqrMagnitude < Radius * Radius
				&& vitals.TryGet(player.SteamId, out var health) && health.Temperature > 41.5f
				&& (!_cooled.TryGetValue(player.SteamId, out var last) || !ReferenceEquals(last, health)))
			{
				behavior.CryoActivate();
				return false;
			}
		}
		return true;
	}

	private bool First(ulong itemId)
	{
		if (itemId == 0 || world.CurrentGeneration is not { } stamp)
		{
			return false;
		}
		if (_generation != (stamp.RunEpoch, stamp.LayerIndex))
		{
			_spent.Clear();
			_cooled.Clear();
			_generation = (stamp.RunEpoch, stamp.LayerIndex);
		}
		return _spent.Add(itemId);
	}

	// Several cores can observe the same delayed vitals report. The native first
	// activation already cools everyone here, so no other core can use that sample.
	private void MarkCooled(Vector2 center)
	{
		var players = entities.RemotePlayers;
		for (var i = 0; i < players.Count; i++)
		{
			var player = players[i];
			if ((new Vector2(player.Position.X, player.Position.Y) - center).sqrMagnitude < Radius * Radius
				&& vitals.TryGet(player.SteamId, out var health) && health.Temperature > 41.5f)
			{
				_cooled[player.SteamId] = health;
			}
		}
	}

	internal void Report(Item item)
	{
		if (!Ready || StandingItems.Is(item) || ItemWorldSync.IsDisplayProxy(item))
		{
			return;
		}
		var id = ItemWorldSync.IsWorldItem(item) ? ItemInstanceId.Read(item) : carried.EnsureRegistered(item, kernel);
		if (First(id))
		{
			var pos = item.transform.position;
			MarkCooled(pos);
			world.Hazards.SendHazardPulse(new HazardPulseMsg
			{
				Kind = HazardPulseKind.CryogenicCore,
				ItemInstanceId = id,
				Position = new NetVector2Msg(pos.x, pos.y),
			});
		}
	}

	internal void ReportBlast(Item? bag, Vector2 position)
	{
		if (!Ready || !session.SessionActive || CallContext.IsWithin(CallContext.Origin.RemoteApply))
		{
			return;
		}
		ulong id = 0;
		if (bag != null)
		{
			id = ItemWorldSync.IsWorldItem(bag) ? ItemInstanceId.Read(bag) : carried.EnsureRegistered(bag, kernel);
			if (!First(id))
			{
				return;
			}
		}
		world.Hazards.SendHazardPulse(new HazardPulseMsg
		{
			Kind = bag == null ? HazardPulseKind.Keypad : HazardPulseKind.GravityBag,
			ItemInstanceId = id,
			Position = new NetVector2Msg(position.x, position.y),
		});
	}

	private bool HasSource(ulong sender, HazardPulseMsg message, Vector2 center)
	{
		if (message.Kind != HazardPulseKind.Keypad)
		{
			var id = message.ItemInstanceId;
			var definition = message.Kind == HazardPulseKind.GravityBag ? "gravbag" : "cryogeniccore";
			return kernel.OwnsCarriedItem(sender, id) && kernel.FindItem(id)?.Identity.DefinitionId == definition;
		}

		// Native keypad explosions are centered on the operator. Allow the
		// original blast's hearing radius for motion since the last pose.
		foreach (var player in entities.RemotePlayers)
		{
			if (player.SteamId == sender && player.StateReceivedMs >= 0)
			{
				return (new Vector2(player.Position.X, player.Position.Y) - center).sqrMagnitude <= 7.5f * 7.5f;
			}
		}
		return false;
	}

	private void Receive(ulong sender, HazardPulseMsg message)
	{
		var id = message.ItemInstanceId;
		var host = session.Role == SessionRole.Host;
		var center = new Vector2(message.Position.X, message.Position.Y);
		if (!Ready || (host && !HasSource(sender, message, center)))
		{
			return;
		}
		var scene = WorldGeneration.world;
		var cell = scene.WorldToBlockPos(center);
		if (cell.x < 0 || cell.x >= scene.width || cell.y < 0 || cell.y >= scene.height || (id != 0 && !First(id)))
		{
			return;
		}

		if (message.Kind == HazardPulseKind.CryogenicCore)
		{
			ReplayCold(center, scene, cell, host);
		}
		else
		{
			using var replay = CallContext.Enter(CallContext.Origin.RemoteApply);
			TrapVisualReplay.ReplayExplosion(message.Kind == HazardPulseKind.GravityBag
				? new ExplosionParams { position = center, disfigureChance = 0.15f }
				: new ExplosionParams
				{
					position = center,
					range = 3f,
					bleedAmount = new RangeF(0f, 2f),
					shrapnelChance = 0f,
					skinDamage = new RangeF(7f, 10f),
					muscleDamage = new RangeF(8f, 10f),
					disfigureChance = 0f,
					boneBreakChance = 0f,
					dislocationChance = 0f,
					velocity = 30f,
					bleedChance = 0.1f,
					skinDamageChance = 0.5f,
					structuralDamage = 200f,
				});
		}
		if (host)
		{
			world.Hazards.SendHazardPulse(message, sender);
		}
	}

	private void ReplayCold(Vector2 center, WorldGeneration scene, Vector2Int cell, bool host)
	{
		MarkCooled(center);
		Utils.Create("Special/CrystalDistort", center, 0f).AddComponent<CrystalDeathAnimation>();
		Sound.Play("droneFire1", center, false, false, null, 1f, 1f, false, false);
		var body = PlayerCamera.main.body;
		if (((Vector2)body.transform.position - center).sqrMagnitude < Radius * Radius)
		{
			body.temperature -= 10f;
		}

		// Only the host commits frozen blocks. Clear the same fluid disk immediately
		// on observers even when the consumed item has already disappeared.
		for (var y = Math.Max(0, cell.y - Radius); y <= Math.Min((int)scene.height - 1, cell.y + Radius); y++)
		{
			for (var x = Math.Max(0, cell.x - Radius); x <= Math.Min((int)scene.width - 1, cell.x + Radius); x++)
			{
				var dx = x - cell.x;
				var dy = y - cell.y;
				if (dx * dx + dy * dy > Radius * Radius)
				{
					continue;
				}
				if (host && FluidManager.main.GetLiquid(x, y) == 6)
				{
					scene.SetBlock(x, y, 37);
				}
				FluidManager.main.SetLiquid(x, y, 0);
			}
		}
	}
}
