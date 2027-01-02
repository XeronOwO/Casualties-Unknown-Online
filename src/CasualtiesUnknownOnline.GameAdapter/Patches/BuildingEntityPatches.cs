using HarmonyLib;
using UnityEngine;
using System;
using Object = UnityEngine.Object;

using CasualtiesUnknownOnline.GameAdapter.World;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Entity drop suppression on the non-attacker side. BuildingEntity's
/// destroy-drop branch (BuildingEntity.CheckDamage) rolls items from the LOCAL
/// Random stream and instantiates them — and the entity's health drops on
/// EVERY side (each side's attack writes locally, the damage stream applies
/// everywhere), so several sides could roll independent drops with different
/// random states. Only the attacker's side executes the branch (it rolls
/// once, locally, and reports the items — the world-item domain materializes
/// identical ones for the peers); every side whose death was applied remotely
/// is marked with RemoteEntityDeath (GameAdapter.OnRemoteBuildingEntityDamaged/
/// Opened) and just destroys the entity. The remote side still replays the
/// destruction particles, dust and sound so the death reads identically to the
/// attacker; the animal-specific death presentation is replayed too, while
/// drops, the experience reward and any other attacker-side side effects stay
/// on the attacker's side. On the attacker side the patch also opens a
/// <see cref="CallContext.Origin.BuildingDeathDrop"/> scope around the death
/// branch so <see cref="ItemPatches.ItemAwakePatch"/> can mark the spawned drops; the
/// marker is the provenance seed for the trap-drop atomic collection.
/// </summary>
[HarmonyPatch(typeof(BuildingEntity), nameof(BuildingEntity.CheckDamage))]
internal static class BuildingEntityCheckDamagePatch
{
	private static readonly AccessTools.FieldRef<BuildingEntity, bool> DeathStarted =
		AccessTools.FieldRefAccess<BuildingEntity, bool>("didDestroyRoutine");

	private static bool Prefix(BuildingEntity __instance, out IDisposable? __state)
	{
		__state = null;
		if (__instance.health is >= 0.5f and < 150f && PatchBridge.Impl is { IsSessionActive: true })
		{
			BuildingRupture.Apply(__instance);
		}

		if (!(__instance.health < 0.5f) || DeathStarted(__instance) || __instance.indestructible)
		{
			return true;
		}

		// The release calls CheckDamage synchronously from the health setter.
		if (CallContext.IsWithin(CallContext.Origin.WorldSnapshot) && __instance.TryGetComponent<MineScript>(out var mine))
		{
			// OnDestroy runs after the snapshot scope has closed.
			MineStateActions.MarkConsumed(mine);
		}
		PatchBridge.Impl?.OnBuildingEntityDestroyed(__instance);
		TrapBuildingHealthScope.MarkDyingCopy(__instance);
		// SetBlock invokes CheckSeating via ChunkUpdated before it returns. A marker added by the
		// caller after the write can only cover a later OnBecameVisible, never this synchronous death.
		var replayedSupportLoss = __instance.requireGround && CallContext.IsReplayedRemoteFact
			&& WorldGeneration.world != null && WorldGeneration.world.GetBlock(__instance.blockPlacedOn) == 0;
		if (replayedSupportLoss || __instance.GetComponent<RemoteEntityDeath>() != null) // Unity object — ==
		{
			DeathStarted(__instance) = true;
			if (!CallContext.IsWithin(CallContext.Origin.WorldSnapshot))
			{
				ReplayDestructionVisuals(__instance);
			}
			Object.Destroy(__instance.gameObject);
			return false;
		}

		// Item.Awake reads the support cell while the original rolls the drops.
		__state = CallContext.EnterBuildingDeathDrop(__instance.requireGround ? (Vector2Int?)__instance.blockPlacedOn : null);
		return true;
	}

	private static void Finalizer(IDisposable? __state) => __state?.Dispose();

	/// <summary>
	/// The remote side's destruction replay — the non-drop part of
	/// BuildingEntity.CheckDamage's death branch, kept
	/// identical so the peer sees the break particles, dust, animal death
	/// presentation and rock sound that the attacker's side saw. Pure
	/// presentation: none of these objects is an item or a building entity, so
	/// the shared domains never see them. The creature-specific effects are
	/// replayed only when the marker came from a live remote death, not from a
	/// world-entry snapshot.
	/// </summary>
	private static void ReplayDestructionVisuals(BuildingEntity entity)
	{
		if (entity.TryGetComponent(out SpriteRenderer spriteRenderer) && spriteRenderer.sprite != null)
		{
			BuildingEntity.CreateBreakParticle(spriteRenderer);
			if (entity.specialShatter)
			{
				var prefab = Resources.Load<GameObject>("Special/CrystalBreakParticle");
				if (prefab != null && Object.Instantiate(prefab, entity.transform.position, entity.transform.rotation)
					.TryGetComponent(out ParticleSystem particle))
				{
					var main = particle.main;
					main.startColor = spriteRenderer.color;
					var shape = particle.shape;
					shape.texture = spriteRenderer.sprite.texture;
					shape.sprite = spriteRenderer.sprite;
					particle.Play();
				}
			}
		}

		Object.Instantiate(Resources.Load<GameObject>("DustBig"), entity.transform.position, Quaternion.identity);
		var death = entity.GetComponent<RemoteEntityDeath>();
		if (entity.animal && death != null && death.ReplayAnimalDeath) // Unity object — ==
		{
			AnimalDeathReplay.Replay(entity);
		}

		Sound.Play("footstep/Rock/11", entity.transform.position, false, true, null, 1f, 1f, false, false);
		if (entity.specialShatter)
		{
			Sound.Play("crystalshatter", entity.transform.position, false, true, null, 1f, 1f, false, false);
		}
	}
}
