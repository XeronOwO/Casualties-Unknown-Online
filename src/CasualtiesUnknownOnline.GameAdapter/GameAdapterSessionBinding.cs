using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// Session wiring for the Game Adapter: binds/unbinds every deep sync domain
/// to the runtime session and applies the adapter-side session-ended resets.
/// Previously this lived in the GameAdapter coordinator partials; as a real
/// top-level class it keeps the facade free of the event/subscription surface.
/// </summary>
internal sealed class GameAdapterSessionBinding(
	GameAdapterDomains domains,
	PlayerInteractionApply playerInteraction,
	RemoteIntentApplier remoteInventoryApply,
	PlayerPushApply pushApply,
	MedicalOperationApply medicalOperationApply,
	ItemKernelAuthority kernel)
{
	public void Bind()
	{
		domains.CharacterDataSync.BindToSession();
		domains.MercenaryRun.BindToSession();
		domains.Renderer.BindToSession();
		domains.ItemApplication.BindToSession();
		domains.ItemReconcile.BindToSession();
		domains.GenItemAuthority.BindToSession();
		domains.StandingMaterializer.BindToSession();
		domains.ItemWorldSync.BindToSession();
		domains.ItemPositionFollow.BindToSession();
		domains.WorldEventSync.BindToSession();
		domains.EntityEventSync.BindToSession();
		domains.HazardPulse.BindToSession();
		domains.DynamiteExplosionSync.BindToSession();
		domains.EntitySpawnSync.BindToSession();
		domains.LabGuardDoors.BindToSession();
		domains.GeyserStateSync.BindToSession();
		domains.RadiationLineSync.BindToSession();
		domains.Story.Bind();
		domains.Spectator.BindToSession();
		domains.RunClockFacts.BindToSession();
		domains.StartingSupplies.BindToSession();
		domains.FluidSync.BindToSession();
		domains.TradeSync.BindToSession();
		domains.TraderSwingSync.BindToSession();
		domains.TraderRecruit.BindToSession();
		domains.Respawn.BindToSession();
		domains.LayerAdvance.BindToSession();
		domains.Reentry.BindToSession();
		domains.SpeechSync.BindToSession();
		domains.RecipeUnlockApply.BindToSession();
		domains.EnemySync.BindToSession();
		domains.EnemyProximity.BindToSession();
		domains.CharacterSoundSync.BindToSession();
		domains.CharacterAttackAnimSync.BindToSession();
		domains.PlayerCombatSync.BindToSession();
		domains.CharacterLandingVisualSync.BindToSession();
		domains.CharacterRagdollSync.BindToSession();
		domains.WorldBloodSync.BindToSession();
		domains.WorldItemImpactSync.BindToSession();
		domains.TutorialClawSync.BindToSession();
		domains.WorldTimeSync.BindToSession();
		domains.Run.BindToSession();
		domains.Session.SessionEnded += OnSessionEnded;
		domains.GenItemApplication.BindToSession();
		domains.TrapLayoutApplication.BindToSession();
		domains.HazardMotion.Bind();
		domains.Items.ItemCarriedSyncReceived += OnItemCarriedSync; // the owner's clone re-renders the moment a carried fact changes
		domains.Items.ItemDropped += OnCarriedItemDropped; // a carried item leaving into the world leaves the fact table (recursive)
		domains.Items.CarriedItemRetired += OnCarriedItemRetired; // a craft report's destroyed carried row leaves the fact table before the post-craft snapshot can announce it
		domains.Items.ItemIdWatermarkReceived += OnItemIdWatermark; // the host granted the id counter — resume from watermark + 1
		domains.Items.CarriedInventoryReceived += OnCarriedInventory; // a guest's starting supplies with self-assigned ids — seed the fact table (clone render + divergence baseline)
		domains.PlayerInteraction.TransferReceived += playerInteraction.OnPlayerInventoryTransfer; // cross-player take: apply the local body mutation and re-report
		domains.PlayerInteraction.CarryStateChanged += playerInteraction.OnCarryStateChanged; // cross-player carry: set/clear the local carried-body driver
		domains.PlayerInteraction.HealReceived += playerInteraction.OnPlayerHealReceived; // cross-player heal: consume the local item and/or apply the target's post-heal state
		kernel.CheckpointRestored += OnCheckpointRestored;
		kernel.BatchCommitted += UpdateCloneInventory;
		kernel.BatchApplied += UpdateCloneInventory;
		kernel.BatchCommitted += domains.LiveLayerModifiers.OnBatch;
		kernel.BatchApplied += domains.LiveLayerModifiers.OnBatch;
		domains.PlayerInteraction.UseReceived += playerInteraction.OnPlayerItemUseReceived; // cross-player consumable use: consume/update the user's item and/or apply the target's post-use state
		domains.PlayerInteraction.UseRefused += playerInteraction.OnPlayerItemUseRefused; // the operator's gesture was refused: ring the game's own deny sound
		domains.PlayerInteraction.RemoteInventoryIntentReceived += remoteInventoryApply.Apply; // native intents replay on the owner's real local body
		domains.PlayerInteraction.PushReceived += pushApply.Apply; // cross-player push: apply local target ragdoll/pusher cost and play the push sound
		domains.PlayerInteraction.MedicalOperations.StateReceived += medicalOperationApply.OnStateReceived; // medical session: refresh local item/body/display with authoritative progress
		domains.PlayerInteraction.MedicalOperations.EndCommittedReceived += medicalOperationApply.OnEndCommittedReceived; // medical session: single terminal local apply

	}

	public void Unbind()
	{
		domains.CharacterDataSync.Unbind();
		domains.MercenaryRun.Unbind();
		domains.Renderer.Unbind();
		domains.ItemApplication.Unbind();
		domains.ItemReconcile.Unbind();
		domains.GenItemAuthority.Unbind();
		domains.StandingMaterializer.Unbind();
		domains.ItemWorldSync.Unbind();
		domains.ItemWorldSync.ResetPending(); // session ended — a pending drop cannot resolve anymore
		domains.BlockBreakSync.ResetPending(); // a pending break's drops are gone with the world
		domains.TrapDrops.Reset(); // a pending destructive trap cannot resolve without the world
		domains.ItemPositionFollow.Unbind();
		PistonPatches.Reset();
		WorldGenerationPanelVisibilityPatch.Reset();
		domains.WorldEventSync.Unbind();
		domains.EntityEventSync.Unbind();
		domains.HazardPulse.Unbind();
		domains.DynamiteExplosionSync.Unbind();
		domains.EntitySpawnSync.Unbind();
		domains.LabGuardDoors.Unbind();
		domains.GeyserStateSync.Unbind();
		domains.RadiationLineSync.Unbind();
		domains.Story.Unbind();
		domains.Spectator.Unbind();
		domains.RunClockFacts.Unbind(); // the last published clock belongs to the dead session
		domains.StartingSupplies.Unbind(); // releases the entry-group subscriptions at adapter teardown; the per-entry re-arm is the local scene report
		domains.FluidSync.Unbind();
		domains.TradeSync.Unbind();
		domains.TraderSwingSync.Unbind();
		domains.TraderRecruit.Unbind();
		domains.Respawn.Unbind();
		domains.LayerAdvance.Unbind();
		domains.Reentry.Unbind();
		domains.SpeechSync.Unbind();
		domains.RecipeUnlockApply.Unbind();
		domains.EnemySync.Unbind();
		domains.EnemyProximity.Unbind();
		domains.CharacterSoundSync.Unbind();
		domains.CharacterAttackAnimSync.Unbind();
		domains.PlayerCombatSync.Unbind();
		domains.CharacterLandingVisualSync.Unbind();
		domains.CharacterRagdollSync.Unbind();
		domains.WorldBloodSync.Unbind();
		domains.WorldItemImpactSync.Unbind();
		domains.TutorialClawSync.Unbind();
		domains.Run.Unbind();
		domains.Session.SessionEnded -= OnSessionEnded;
		domains.GenItemApplication.Unbind();
		domains.TrapLayoutApplication.Unbind();
		domains.HazardMotion.Unbind();
		domains.Items.ItemCarriedSyncReceived -= OnItemCarriedSync;
		domains.Items.ItemDropped -= OnCarriedItemDropped;
		domains.Items.CarriedItemRetired -= OnCarriedItemRetired;
		domains.Items.ItemIdWatermarkReceived -= OnItemIdWatermark;
		domains.Items.CarriedInventoryReceived -= OnCarriedInventory;
		domains.PlayerInteraction.TransferReceived -= playerInteraction.OnPlayerInventoryTransfer;
		domains.PlayerInteraction.CarryStateChanged -= playerInteraction.OnCarryStateChanged;
		domains.PlayerInteraction.HealReceived -= playerInteraction.OnPlayerHealReceived;
		kernel.CheckpointRestored -= OnCheckpointRestored;
		kernel.BatchCommitted -= UpdateCloneInventory;
		kernel.BatchApplied -= UpdateCloneInventory;
		kernel.BatchCommitted -= domains.LiveLayerModifiers.OnBatch;
		kernel.BatchApplied -= domains.LiveLayerModifiers.OnBatch;
		domains.LiveLayerModifiers.Reset();
		domains.PlayerInteraction.UseReceived -= playerInteraction.OnPlayerItemUseReceived;
		domains.PlayerInteraction.UseRefused -= playerInteraction.OnPlayerItemUseRefused;
		domains.PlayerInteraction.RemoteInventoryIntentReceived -= remoteInventoryApply.Apply;
		domains.PlayerInteraction.PushReceived -= pushApply.Apply;
		domains.PlayerInteraction.MedicalOperations.StateReceived -= medicalOperationApply.OnStateReceived;
		domains.PlayerInteraction.MedicalOperations.EndCommittedReceived -= medicalOperationApply.OnEndCommittedReceived;

	}

	private void OnCheckpointRestored(GameCheckpoint checkpoint) => NativeFleshRebuilderResult.OnCheckpointRestored(domains, checkpoint);

	private void OnSessionEnded()
	{
		domains.Story.Reset();
		domains.LayerAdvance.ClearPodRequest();
		domains.CargoTeam.Reset();
		domains.DrillPodRepair.Reset();
		domains.ScrapEater.Reset();
		domains.BatteryCharger.Reset();
		PistonPatches.Reset();
		WorldGenerationPanelVisibilityPatch.Reset();
		domains.CharacterDataSync.ResetSessionState();
		domains.ItemWorldSync.ResetPending();
		domains.BlockBreakSync.ResetPending();
		// A restored cut the world never consumed dies with the session: without
		// this the next run's first generation would be mistaken for the generation
		// the cut was restored for and would receive the old world's keypad codes,
		// geyser liquid types and partial block damage.
		domains.NativeWorldFacts.CancelPendingRestore();
		domains.TrapLayoutApplication.Reset();
		domains.HazardMotion.Reset();
		domains.GeyserStateSync.Reset();
		domains.EntityEventSync.ResetSessionState();
		domains.EnemySync.ResetSessionState();
		domains.EntitySpawnSync.ResetPendingRemoteSpawns();
		domains.LabGuardDoors.Reset();
		domains.TrapDrops.Reset();
		domains.TraderRecruit.Reset();
		domains.HeaterCookSync.Reset();
		domains.CharacterRagdollSync.Reset();
		domains.Gate.ResetSessionState();
		domains.ItemPositionAuthority.ResetSessionState();
		domains.StandingMaterializer.ResetSessionState(); // the carried rows' incarnations die with the session
		domains.LimbItemTransform.ResetSessionState(); // a take-off in flight belongs to the world it started in
		domains.FluidSync.ResetSessionState();
		domains.TradeSync.ResetSessionState();
		domains.Renderer.DestroyAllClones();
		// The drag gesture's label belongs to the world that is ending: a drag the session's end interrupts
		// never sees another while-dragging frame, so nothing else would clear it.
		domains.DragUse.EndDrag();
		domains.DragUseCue.Clear();
	}

	private void OnItemCarriedSync(ulong owner, CharacterItemMsg item, bool slotKnown) =>
		domains.CharacterDataSync.ApplyCarriedSync(owner, item, slotKnown);

	private void OnItemIdWatermark(ulong counter)
	{
		domains.ItemIds.SetWatermark(counter);
		// The host grants the watermark on every handshake completion — the join AND
		// the reconnect. That grant is the second registration edge (sync-coverage row
		// I8): a rejoined guest restores its world instead of generating one, so the
		// generation-finished edge never fires and the host's transfer table would
		// otherwise stay empty for its self-assigned ids.
		domains.Items.ArmCarriedInventoryRegistration("the host granted the id watermark (join/reconnect)");
	}

	private void OnCarriedInventory(ulong owner, IReadOnlyList<CharacterItemMsg> items) =>
		domains.CharacterDataSync.ApplyCarriedInventory(owner, items);

	private void OnCarriedItemDropped(ulong itemId, CharacterItemMsg item, NetVector2 pos, NetVector2 vel, ulong parentItemId, float rotation, float angularVelocity, NetVector2 parentPos) =>
		domains.CharacterDataSync.RemoveCarriedItem(itemId);

	/// <summary>
	/// The craft report is the destruction event for a carried row (a consumed material), and it names the
	/// owner the host's own record attributed the id to: retire that owner's clone fact table row through the
	/// fact table's targeted seam, before the post-craft snapshot arrives. The snapshot that follows then
	/// finds the row already gone instead of warning that it left without an event
	/// (<c>CloneFactTable.WarnOnDivergence</c>).
	/// </summary>
	private void OnCarriedItemRetired(ulong owner, ulong itemId) => domains.CharacterDataSync.RetireCarriedItem(owner, itemId);

	// The native body result goes only to participants. Every observer keeps the displayed inventories current.
	private void UpdateCloneInventory(CommittedBatch batch)
	{
		for (var i = 0; i < batch.Events.Count; i++)
		{
			if (batch.Events[i] is ItemDestroyedEvent destroyed)
			{
				domains.CharacterDataSync.RemoveCarriedItem(destroyed.Identity.InstanceId);
			}
			else if (batch.Events[i] is PlayerInventoryTransferEvent transfer)
			{
				domains.FactTable.ApplyTransfer(transfer, domains.Session.LocalSteamId);
			}
		}
	}
}
