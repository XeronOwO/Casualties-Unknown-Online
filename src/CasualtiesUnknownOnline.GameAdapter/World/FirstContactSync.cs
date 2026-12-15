using System.Collections;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Only the winning contact can heal a body or select a swap partner. Restore has no body effects.</summary>
internal sealed class FirstContactSync(IWorldControl world, ISessionControl session, TrapStateRegistry state, ItemKernelAuthority kernel,
	ICharacterDataControl characters, RemotePlayerRenderer renderer)
{
	private bool Ready => session.SessionActive && session.LocalInWorld && HarmonyTraverse.HasLiveWorld
		&& WorldGeneration.world.worldExists && !HarmonyTraverse.IsRegenerating();

	internal void Bind()
	{
		kernel.BatchCommitted += Apply;
		kernel.BatchApplied += Apply;
	}

	internal void Unbind()
	{
		kernel.BatchCommitted -= Apply;
		kernel.BatchApplied -= Apply;
	}

	internal void Touch(EntityEventKind kind, Vector2 mount, WorldGenerationMsg generation)
	{
		if (!Ready)
		{
			return;
		}
		if (session.Role == SessionRole.Host)
		{
			Commit(session.LocalSteamId, kind, mount);
		}
		else
		{
			world.SendEntityEvent(new EntityEventMsg
			{
				Kind = kind,
				Position = new NetVector2Msg(mount.x, mount.y),
				ExactPlacement = true,
				Generation = generation,
			});
		}
	}

	internal void Receive(ulong sender, EntityEventMsg msg)
	{
		if (!Ready || session.Role != SessionRole.Host || !session.TryGetMember(sender, out var peer) || !peer.Handshaken || !peer.InWorld
			|| !EntityEventProfiles.ValidFirstContact(msg) || world.CurrentGeneration is not { } current
			|| WorldReportGeneration.Relate(new WorldReportGeneration(current.RunEpoch, current.LayerIndex), msg.Generation) != WorldGenerationRelation.Current)
		{
			return;
		}
		Commit(sender, msg.Kind, new Vector2(msg.Position.X, msg.Position.Y));
	}

	private void Commit(ulong actor, EntityEventKind kind, Vector2 mount)
	{
		var address = EntityPosition.FromPlacement(mount.x, mount.y);
		if (state.AlreadyConsumed(kind, address))
		{
			return;
		}
		if (kind == EntityEventKind.MedStationHealed)
		{
			var station = FindStation(mount);
			if (station != null && !Traverse.Create(station).Field("didHeal").GetValue<bool>())
			{
				state.TryUseContact(actor, kind, address, null);
			}
			return;
		}
		var effect = kind == EntityEventKind.CrystalHealingUsed ? "CrystalHealing" : "CrystalShy";
		var crystal = CrystalStateActions.Find(mount, effect);
		if (crystal == null || CrystalEffectAccess.IsActivated(crystal, effect))
		{
			return;
		}
		var exchange = kind == EntityEventKind.CrystalShySwapped ? SelectExchange(crystal) : null;
		state.TryUseContact(actor, kind, address, exchange);
	}

	private static CrystalExchange? SelectExchange(CrystalBehaviour crystal)
	{
		// Preserve native collider order, including a self match and the no-match case.
		var self = crystal.transform;
		foreach (var collider in Physics2D.OverlapCircleAll(self.position, 64f, LayerMask.GetMask("Ground")))
		{
			if (collider.TryGetComponent<CrystalBehaviour>(out var other) && other.build != null)
			{
				var mount = GeneratedBuildingMount.PositionOf(other.build);
				var target = other.transform;
				return new CrystalExchange(EntityPosition.FromPlacement(mount.x, mount.y),
					target.position.x, target.position.y, target.eulerAngles.z, self.position.x, self.position.y, self.eulerAngles.z);
			}
		}
		return null;
	}

	private void Apply(CommittedBatch batch)
	{
		foreach (var entry in batch.Events)
		{
			if (entry is TrapConsumedEvent { Position.Placement: { } point } fact
				&& EntityEventProfiles.IsFirstContact((EntityEventKind)fact.Kind) && Ready)
			{
				using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
				if (fact.Kind == (int)EntityEventKind.MedStationHealed)
				{
					Treat(new Vector2(point.X, point.Y), batch.Actor.Value);
					continue;
				}
				ApplyContact((EntityEventKind)fact.Kind, new Vector2(point.X, point.Y), fact.Exchange,
					live: true, recipient: batch.Actor.Value == session.LocalSteamId);
			}
		}
	}

	internal static bool Restore(EntityEventMsg msg)
	{
		var point = new Vector2(msg.Position.X, msg.Position.Y);
		if (msg.Kind == EntityEventKind.MedStationHealed)
		{
			var station = FindStation(point);
			return station != null && TrapStateActions.ApplyMedStation(station, false) != TrapActionOutcome.NotApplicable;
		}
		return ApplyContact(msg.Kind, point, msg.Exchange, live: false, recipient: false);
	}

	private static MedStationScript? FindStation(Vector2 point)
	{
		foreach (var station in Object.FindObjectsByType<MedStationScript>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (station.TryGetComponent<BuildingEntity>(out var building) && building.health > 0f
				&& GeneratedBuildingMount.PositionOf(building).Equals(point))
			{
				return station;
			}
		}
		return null;
	}

	private void Treat(Vector2 point, ulong actor)
	{
		var station = FindStation(point);
		if (station == null || TrapStateActions.ApplyMedStation(station, true) != TrapActionOutcome.Applied || PlayerCamera.main == null)
		{
			return;
		}
		if (actor == session.LocalSteamId)
		{
			var body = PlayerCamera.main.body;
			if (body != null)
			{
				station.StartCoroutine("HealBody", body);
			}
		}
		else if (world.CurrentGeneration is { } generation && session.TryGetMember(actor, out var peer))
		{
			// A distant station may be culled on the host. Its player's treatment still runs.
			PlayerCamera.main.StartCoroutine(ObserveTreatment(station, actor, peer, generation));
		}
	}

	private IEnumerator ObserveTreatment(MedStationScript station, ulong actor, MemberPresenceTable.MemberPresence peer, WorldGenerationMsg generation)
	{
		var line = station.GetComponent<LineRenderer>();
		var elapsed = 0f;
		try
		{
			while (station != null && Ready && session.TryGetMember(actor, out var current) && ReferenceEquals(current, peer)
				&& peer.Handshaken && peer.InWorld && world.CurrentGeneration is { } now
				&& generation.RunEpoch == now.RunEpoch && generation.LayerIndex == now.LayerIndex)
			{
				if (elapsed >= 3f)
				{
					if (session.Role == SessionRole.Host)
					{
						characters.CompleteStationHealing(actor);
					}
					yield break;
				}
				if (line != null && renderer.TryGetRemoteBody(actor, out var target) && target != null && target.limbs is { Length: > 1 })
				{
					line.enabled = true;
					line.SetPosition(0, station.transform.position);
					line.SetPosition(1, target.limbs[1].transform.position);
				}
				elapsed += Time.deltaTime;
				yield return null;
			}
		}
		finally
		{
			if (line != null)
			{
				line.enabled = false;
			}
		}
	}

	private static bool ApplyContact(EntityEventKind kind, Vector2 point, CrystalExchange? exchange, bool live, bool recipient)
	{
		if (kind == EntityEventKind.CrystalHealingUsed)
		{
			var healing = CrystalStateActions.Find(point, "CrystalHealing");
			if (healing == null)
			{
				return !live;
			}
			if (recipient && PlayerCamera.main != null && PlayerCamera.main.body != null && PlayerCamera.main.body.alive
				&& CrystalEffectAccess.Find(healing, "CrystalHealing") is CrystalEffect native)
			{
				native.Touched(PlayerCamera.main.body.gameObject);
				return CrystalEffectAccess.IsActivated(healing, "CrystalHealing");
			}
			var outcome = CrystalEffectAccess.TryActivate(healing, "CrystalHealing");
			if (outcome == TrapActionOutcome.Applied)
			{
				healing.SetColor(Color.black);
				if (live)
				{
					Sound.Play("crystalheal", healing.transform.position, true, false, null, 1f, 1f, false, false);
				}
			}
			return outcome != TrapActionOutcome.NotApplicable;
		}

		var source = CrystalStateActions.Find(point, "CrystalShy");
		var activated = source != null && CrystalEffectAccess.TryActivate(source, "CrystalShy") == TrapActionOutcome.Applied;
		if (exchange?.Other.Placement is { } mount)
		{
			// Absolute poses keep the surviving partner correct even when the other side has since shattered.
			var other = CrystalStateActions.Find(new Vector2(mount.X, mount.Y));
			Move(other, exchange.OtherX, exchange.OtherY, exchange.OtherAngle);
			Move(source, exchange.X, exchange.Y, exchange.Angle);
			if (live && activated)
			{
				Sound.Play("observerlaugh", new Vector2(exchange.X, exchange.Y), true, false, null, 1f, 1f, false, false);
			}
		}
		return !live || source != null;
	}

	private static void Move(CrystalBehaviour? crystal, float x, float y, float angle)
	{
		if (crystal != null)
		{
			crystal.transform.SetPositionAndRotation(new Vector2(x, y), Quaternion.Euler(0f, 0f, angle));
		}
	}
}
